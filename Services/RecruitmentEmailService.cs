using System.Globalization;
using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace WorkforceManagement.Api.Services;

public class RecruitmentEmailService
{
    private readonly SmtpEmailOptions _opts;
    private readonly ILogger<RecruitmentEmailService> _logger;

    public RecruitmentEmailService(IOptions<SmtpEmailOptions> opts, ILogger<RecruitmentEmailService> logger)
    {
        _opts = opts.Value;
        _logger = logger;
    }

    public async Task SendInterviewInviteAsync(
        string toEmail,
        string fullName,
        string jobTitle,
        DateTime interviewAt,
        string location,
        string? extraMessage,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(toEmail))
            throw new InvalidOperationException("Ứng viên chưa có email.");

        if (!_opts.Enabled)
            throw new InvalidOperationException("Gửi email chưa bật. Đặt Smtp:Enabled = true trong appsettings.");

        if (string.IsNullOrWhiteSpace(_opts.Host) || string.IsNullOrWhiteSpace(_opts.FromEmail))
            throw new InvalidOperationException("Chưa cấu hình SMTP (Host, FromEmail) trong appsettings.");

        var culture = CultureInfo.GetCultureInfo("vi-VN");
        var when = interviewAt.ToString("dddd, dd/MM/yyyy 'lúc' HH:mm", culture);
        var subject = $"Lịch phỏng vấn — {jobTitle} | Passion Cafe";
        var noteBlock = string.IsNullOrWhiteSpace(extraMessage) ? "" : $"\nGhi chú thêm: {extraMessage.Trim()}\n";

        var body = $"""
            Xin chào {fullName},

            Passion Cafe trân trọng mời bạn tham gia buổi phỏng vấn cho vị trí: {jobTitle}.

            Thời gian: {when}
            Địa điểm: {location.Trim()}
            {noteBlock}
            Vui lòng có mặt đúng giờ và mang CMND/CCCD. Nếu cần đổi lịch, hãy phản hồi email này.

            Trân trọng,
            Passion Cafe — Bộ phận Tuyển dụng
            """;

        using var message = new MailMessage
        {
            From = new MailAddress(_opts.FromEmail, _opts.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false,
        };
        message.To.Add(new MailAddress(toEmail.Trim(), fullName));

        using var client = new SmtpClient(_opts.Host, _opts.Port)
        {
            EnableSsl = _opts.UseSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };

        if (!string.IsNullOrWhiteSpace(_opts.Username))
            client.Credentials = new NetworkCredential(_opts.Username, _opts.Password ?? "");

        await client.SendMailAsync(message, ct);
        _logger.LogInformation("Interview invite sent to {Email} for {Job}", toEmail, jobTitle);
    }
}
