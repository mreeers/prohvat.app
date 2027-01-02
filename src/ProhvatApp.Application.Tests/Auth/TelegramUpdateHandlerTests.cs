using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Infrastructure.Services;
using Xunit;

namespace ProhvatApp.Application.Tests.Auth;

public class TelegramUpdateHandlerTests
{
    private static JsonElement ParseUpdate(long chatId, string text, string firstName = "Alex")
    {
        var json = JsonSerializer.Serialize(new
        {
            update_id = 1001,
            message = new
            {
                chat = new { id = chatId },
                from = new { first_name = firstName },
                text
            }
        });
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Theory]
    [InlineData("/start", "Привет, Alex!", "🗺️ Открыть карту PROHVAT")]
    [InlineData("/start@ProhvatApp", "Привет, Alex!", "🗺️ Открыть карту PROHVAT")]
    [InlineData("/company", "Компания", "🤝 Найти компанию")]
    [InlineData("/sos", "SOS", "🚨 Открыть SOS")]
    [InlineData("/help", "Доступные команды", "🗺️ Открыть PROHVAT")]
    public async Task HandleUpdateAsync_KnownCommand_SendsExpectedReply(
        string commandText,
        string expectedTextFragment,
        string expectedButton)
    {
        var botMock = new Mock<ITelegramBotService>();
        var handler = new TelegramUpdateHandler(botMock.Object);

        await handler.HandleUpdateAsync(ParseUpdate(424242, commandText), CancellationToken.None);

        botMock.Verify(
            b => b.SendMessageAsync(
                424242,
                It.Is<string>(s => s.Contains(expectedTextFragment)),
                expectedButton,
                "/",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task HandleUpdateAsync_PlainText_DoesNotSendReply()
    {
        var botMock = new Mock<ITelegramBotService>();
        var handler = new TelegramUpdateHandler(botMock.Object);

        await handler.HandleUpdateAsync(ParseUpdate(424242, "просто сообщение"), CancellationToken.None);

        botMock.Verify(
            b => b.SendMessageAsync(
                It.IsAny<long>(),
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
