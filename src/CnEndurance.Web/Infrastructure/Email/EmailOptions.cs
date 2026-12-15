namespace CnEndurance.Web.Infrastructure.Email;

public class EmailOptions
{
    public const string Section = "Email";

    public string FromAddress { get; set; } = "nao-responda@cnendurance.local";
    public string FromName { get; set; } = "CN Endurance";
    public SmtpOptions Smtp { get; set; } = new();

    public class SmtpOptions
    {
        public string Host { get; set; } = "localhost";
        public int Port { get; set; } = 1025;
        public string? Username { get; set; }
        public string? Password { get; set; }
        /// <summary>None | Auto | StartTls | SslOnConnect (MailKit SecureSocketOptions). Mailpit: None.</summary>
        public string Security { get; set; } = "None";
    }
}
