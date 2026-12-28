using System.Net;
using System.Net.Sockets;
using System.Text;
using Infrastructure.Options.Email;
using Infrastructure.Services.Email;
using Microsoft.Extensions.Options;
using MimeKit;

namespace UnitTests.Infrastructure.Services.Email;

public sealed class SmtpEmailSenderTests
{
    [Fact]
    public async Task SendAsync_WithoutCredentials_DeliversHtmlMessageWithoutAuthenticating()
    {
        await using var server = FakeSmtpServer.Start();
        var sender = CreateSender(server.Port, username: null, password: null);

        await sender.SendAsync(
            "person@example.test",
            "Welcome to CRM",
            "<html><body><strong>Hello Casey</strong></body></html>",
            TestContext.Current.CancellationToken);

        await server.Completion;

        Assert.False(server.Authenticated);
        Assert.Contains("no-reply@crm.example.test", server.MailFrom);
        Assert.Contains("person@example.test", Assert.Single(server.Recipients));

        var message = server.LoadMessage();
        Assert.Equal("Welcome to CRM", message.Subject);
        Assert.Equal("<html><body><strong>Hello Casey</strong></body></html>", message.HtmlBody?.TrimEnd('\r', '\n'));
        Assert.Equal("person@example.test", Assert.Single(message.To.Mailboxes).Address);
        var from = Assert.Single(message.From.Mailboxes);
        Assert.Equal("no-reply@crm.example.test", from.Address);
        Assert.Equal("Enterprise CRM", from.Name);
    }

    [Theory]
    [InlineData("   ", "smtp-password")]
    [InlineData("smtp-user", "   ")]
    [InlineData(null, null)]
    public async Task SendAsync_WhenCredentialsAreMissingOrWhitespace_SkipsAuthentication(
        string? username,
        string? password)
    {
        await using var server = FakeSmtpServer.Start();
        var sender = CreateSender(server.Port, username, password);

        await sender.SendAsync(
            "person@example.test",
            "No auth",
            "<p>Body</p>",
            TestContext.Current.CancellationToken);

        await server.Completion;

        Assert.False(server.Authenticated);
        Assert.Equal("No auth", server.LoadMessage().Subject);
    }

    [Fact]
    public async Task SendAsync_WhenUseStartTlsEnabled_AttemptsStartTlsConnection()
    {
        await using var server = FakeSmtpServer.Start();
        var options = new SmtpOptions
        {
            Host = "127.0.0.1",
            Port = server.Port,
            UseStartTls = true,
            Username = null,
            Password = null
        };
        var sender = new SmtpEmailSender(Options.Create(options), Options.Create(CreateEmailOptions()));

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await Assert.ThrowsAsync<MailKit.Net.Smtp.SmtpCommandException>(() =>
            sender.SendAsync("person@example.test", "TLS subject", "<p>TLS body</p>", cts.Token));

        Assert.True(server.StartTlsRequested);
    }

    [Fact]
    public async Task SendAsync_WithCredentials_AuthenticatesBeforeSendingAndDisconnectsCleanly()
    {
        await using var server = FakeSmtpServer.Start();
        var sender = CreateSender(server.Port, username: "smtp-user", password: "smtp-password");

        await sender.SendAsync(
            "other@example.test",
            "Authenticated message",
            "<p>Authenticated body</p>",
            TestContext.Current.CancellationToken);

        await server.Completion;

        Assert.True(server.Authenticated);
        Assert.Contains("other@example.test", Assert.Single(server.Recipients));
        Assert.Equal("<p>Authenticated body</p>", server.LoadMessage().HtmlBody?.TrimEnd('\r', '\n'));
    }

    private static SmtpEmailSender CreateSender(int port, string? username, string? password)
    {
        var options = new SmtpOptions
        {
            Host = "127.0.0.1",
            Port = port,
            UseStartTls = false,
            Username = username,
            Password = password
        };
        return new SmtpEmailSender(Options.Create(options), Options.Create(CreateEmailOptions()));
    }

    private static EmailOptions CreateEmailOptions() => new()
    {
        SenderEmail = "no-reply@crm.example.test",
        SenderName = "Enterprise CRM",
        ApplicationName = "Enterprise CRM"
    };

    private sealed class FakeSmtpServer : IAsyncDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(30));
        private readonly Task _loop;
        private string? _rawMessage;

        private FakeSmtpServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _loop = RunAsync();
        }

        public int Port { get; }
        public bool Authenticated { get; private set; }
        public bool StartTlsRequested { get; private set; }
        public string? MailFrom { get; private set; }
        public List<string> Recipients { get; } = [];

        public Task Completion => _loop;

        public static FakeSmtpServer Start() => new();

        public MimeMessage LoadMessage()
        {
            Assert.NotNull(_rawMessage);
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(_rawMessage));
            return MimeMessage.Load(stream);
        }

        public async ValueTask DisposeAsync()
        {
            await _timeout.CancelAsync();
            _listener.Stop();
            try
            {
                await _loop;
            }
            catch
            {
                // Cleanup only: test assertions surface protocol failures via Completion.
            }
            _timeout.Dispose();
        }

        private async Task RunAsync()
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync(_timeout.Token);
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII);
                using var writer = new StreamWriter(stream, Encoding.ASCII)
                {
                    NewLine = "\r\n",
                    AutoFlush = true
                };

                await writer.WriteLineAsync("220 localhost ESMTP FakeServer");

                while (!_timeout.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(_timeout.Token);
                    if (line is null)
                        break;

                    if (line.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase) ||
                        line.StartsWith("HELO", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("250-localhost");
                        await writer.WriteLineAsync("250-STARTTLS");
                        await writer.WriteLineAsync("250-AUTH PLAIN LOGIN");
                        await writer.WriteLineAsync("250 8BITMIME");
                    }
                    else if (line.StartsWith("STARTTLS", StringComparison.OrdinalIgnoreCase))
                    {
                        StartTlsRequested = true;
                        await writer.WriteLineAsync("454 4.7.0 TLS not available due to temporary reason");
                        break;
                    }
                    else if (line.StartsWith("AUTH PLAIN ", StringComparison.OrdinalIgnoreCase))
                    {
                        Authenticated = true;
                        await writer.WriteLineAsync("235 2.7.0 Authentication successful");
                    }
                    else if (line.StartsWith("AUTH PLAIN", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("334 ");
                        _ = await reader.ReadLineAsync(_timeout.Token);
                        Authenticated = true;
                        await writer.WriteLineAsync("235 2.7.0 Authentication successful");
                    }
                    else if (line.StartsWith("AUTH LOGIN", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("334 VXNlcm5hbWU6");
                        _ = await reader.ReadLineAsync(_timeout.Token);
                        await writer.WriteLineAsync("334 UGFzc3dvcmQ6");
                        _ = await reader.ReadLineAsync(_timeout.Token);
                        Authenticated = true;
                        await writer.WriteLineAsync("235 2.7.0 Authentication successful");
                    }
                    else if (line.StartsWith("MAIL FROM:", StringComparison.OrdinalIgnoreCase))
                    {
                        MailFrom = line;
                        await writer.WriteLineAsync("250 2.1.0 Ok");
                    }
                    else if (line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase))
                    {
                        Recipients.Add(line);
                        await writer.WriteLineAsync("250 2.1.1 Ok");
                    }
                    else if (line.StartsWith("DATA", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("354 End data with <CRLF>.<CRLF>");
                        var message = new StringBuilder();
                        while (true)
                        {
                            var dataLine = await reader.ReadLineAsync(_timeout.Token) ?? string.Empty;
                            if (dataLine == ".")
                                break;
                            message.Append(dataLine).Append("\r\n");
                        }
                        _rawMessage = message.ToString();
                        await writer.WriteLineAsync("250 2.0.0 Ok: queued");
                    }
                    else if (line.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("221 2.0.0 Bye");
                        break;
                    }
                    else
                    {
                        await writer.WriteLineAsync("250 Ok");
                    }
                }

                _listener.Stop();
            }
            catch (Exception) when (_timeout.IsCancellationRequested)
            {
                _listener.Stop();
            }
        }
    }
}
