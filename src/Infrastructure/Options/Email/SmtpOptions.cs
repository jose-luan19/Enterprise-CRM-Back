namespace Infrastructure.Options.Email;

public sealed class SmtpOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; }
    public bool UseStartTls { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
}
