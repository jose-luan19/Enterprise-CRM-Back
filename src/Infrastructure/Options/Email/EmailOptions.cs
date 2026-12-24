namespace Infrastructure.Options.Email;

public sealed class EmailOptions
{
    public string SenderEmail { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string ApplicationName { get; set; } = string.Empty;
}
