namespace Coshkat.Web.Services.WhatsApp;

public interface IWhatsAppService
{
    Task<WhatsAppSendResult> SendTextAsync(string phone, string message, CancellationToken ct = default);
}

public record WhatsAppSendResult(bool Success, string? Error = null);
