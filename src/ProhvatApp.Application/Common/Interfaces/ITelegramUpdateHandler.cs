using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ProhvatApp.Application.Common.Interfaces;

public interface ITelegramUpdateHandler
{
    Task HandleUpdateAsync(JsonElement update, CancellationToken cancellationToken = default);
}
