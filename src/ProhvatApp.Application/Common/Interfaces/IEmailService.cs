using System.Threading;
using System.Threading.Tasks;

namespace ProhvatApp.Application.Common.Interfaces;

public interface IEmailService
{
    Task SendPasswordResetEmailAsync(string toEmail, string userName, string resetLink, CancellationToken cancellationToken = default);
}
