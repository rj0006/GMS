using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using Gms.Infrastructure;

namespace Gms.Services;

public class MailSender(IOptions<SmtpSettings> options, ILogger<MailSender> log)
{
    private readonly SmtpSettings _smtp = options.Value;

    public bool IsConfigured => _smtp.IsConfigured;

    public async Task<bool> SendAsync(string to, string fromName, string subject, string body)
    {
        if (!_smtp.IsConfigured)
            return false;

        using var message = new MailMessage { From = new MailAddress(_smtp.From, fromName), Subject = subject, Body = body };
        message.To.Add(to);
        try
        {
            using var client = new SmtpClient(_smtp.Host, _smtp.Port) { EnableSsl = _smtp.EnableSsl, Timeout = 30000 };
            if (_smtp.User != "")
                client.Credentials = new NetworkCredential(_smtp.User, _smtp.Password);
            await client.SendMailAsync(message);
            return true;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Mail to a member failed.");
            return false;
        }
    }
}
