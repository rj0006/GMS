using System.Net;
using System.Net.Mail;
using Dapper;
using Microsoft.Extensions.Options;
using Npgsql;
using Gms.Infrastructure;

namespace Gms.Services;

public class ReminderRow
{
    public long TenantId { get; set; }
    public long MembershipId { get; set; }
    public string Kind { get; set; } = "";
    public string MemberName { get; set; } = "";
    public string Email { get; set; } = "";
    public DateTime EndDate { get; set; }
    public string PlanName { get; set; } = "";
    public string GymName { get; set; } = "";
    public string? GymPhone { get; set; }
}

public class ReminderWorker(NpgsqlDataSource dataSource, IOptions<SmtpSettings> options, ILogger<ReminderWorker> log) : BackgroundService
{
    private readonly SmtpSettings _smtp = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (!_smtp.IsConfigured)
        {
            log.LogInformation("Email reminders are off: Smtp:Host and Smtp:From are not set.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try { await RunOnceAsync(stop); }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Reminder run failed."); }
        }
        while (await timer.WaitForNextTickAsync(stop));
    }

    private async Task RunOnceAsync(CancellationToken stop)
    {
        await using var cn = await dataSource.OpenConnectionAsync(stop);
        var due = (await cn.QueryAsync<ReminderRow>("SELECT * FROM reminder_due()")).ToList();

        foreach (var row in due)
        {
            var sent = await TrySendAsync(row);
            await cn.ExecuteAsync("SELECT reminder_record(@TenantId, @MembershipId, @Kind, @Email, @Sent)",
                new { row.TenantId, row.MembershipId, row.Kind, row.Email, Sent = sent });
        }
        if (due.Count > 0)
            log.LogInformation("Reminders processed: {Count}.", due.Count);
    }

    private async Task<bool> TrySendAsync(ReminderRow row)
    {
        var endDate = row.EndDate.ToString("dd MMM yyyy");
        var when = row.Kind == "EXPIRY_0" ? "ends today" : "ends in 3 days, on " + endDate;
        var contact = string.IsNullOrWhiteSpace(row.GymPhone) ? "" : $"\nFor any help, call us on {row.GymPhone}.";

        using var message = new MailMessage
        {
            From = new MailAddress(_smtp.From, row.GymName),
            Subject = $"Your {row.GymName} membership {(row.Kind == "EXPIRY_0" ? "ends today" : "ends in 3 days")}",
            Body = $"Hello {row.MemberName},\n\nYour {row.PlanName} plan at {row.GymName} {when}.\nPlease renew to continue without a break.{contact}\n\nThank you,\n{row.GymName}"
        };
        message.To.Add(row.Email);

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
            log.LogWarning(ex, "Reminder mail failed for membership {Id}.", row.MembershipId);
            return false;
        }
    }
}
