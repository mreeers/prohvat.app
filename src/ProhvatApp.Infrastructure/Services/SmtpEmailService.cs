using System;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Infrastructure.Services;

public class SmtpEmailService : IEmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IConfiguration configuration, ILogger<SmtpEmailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendPasswordResetEmailAsync(
        string toEmail,
        string userName,
        string resetLink,
        CancellationToken cancellationToken = default)
    {
        var host = _configuration["Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            _logger.LogInformation("SMTP не настроен (Smtp:Host пуст): письмо для сброса пароля не отправлено.");
            return;
        }

        var port = int.TryParse(_configuration["Smtp:Port"], out var parsedPort) ? parsedPort : 587;
        var user = _configuration["Smtp:User"];
        var pass = _configuration["Smtp:Pass"];
        var from = _configuration["Smtp:From"];
        if (string.IsNullOrWhiteSpace(from))
            from = string.IsNullOrWhiteSpace(user) ? "noreply@prohvat.app" : user;

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(from, "PROHVAT.APP"),
                Subject = "Сброс пароля — PROHVAT.APP",
                Body = $"Привет, {userName}!\n\n" +
                       "Вы запросили сброс пароля в PROHVAT.APP.\n" +
                       $"Перейдите по ссылке (действует 30 минут):\n{resetLink}\n\n" +
                       "Если это были не вы — просто проигнорируйте письмо.",
                IsBodyHtml = false
            };
            message.To.Add(toEmail);

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = port != 25,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false
            };

            if (!string.IsNullOrWhiteSpace(user))
                client.Credentials = new NetworkCredential(user, pass ?? string.Empty);

            await client.SendMailAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось отправить письмо для сброса пароля.");
        }
    }
}
