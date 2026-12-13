using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Coshkat.Web.Services.WhatsApp;

public class UltraMsgWhatsAppService : IWhatsAppService
{
    private readonly HttpClient _http;
    private readonly WhatsAppOptions _options;
    private readonly ILogger<UltraMsgWhatsAppService> _logger;

    public UltraMsgWhatsAppService(
        HttpClient http,
        IOptions<WhatsAppOptions> options,
        ILogger<UltraMsgWhatsAppService> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<WhatsAppSendResult> SendTextAsync(string phone, string message, CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("WhatsApp disabled — skipping send");
            return new WhatsAppSendResult(false, "WhatsApp غير مفعّل");
        }

        if (string.IsNullOrWhiteSpace(_options.InstanceId) || string.IsNullOrWhiteSpace(_options.Token))
            return new WhatsAppSendResult(false, "بيانات UltraMsg غير مُعدّة");
        if (!Regex.IsMatch(_options.InstanceId, "^instance[0-9]+$"))
            return new WhatsAppSendResult(false, "معرّف UltraMsg غير صالح");

        var normalized = NormalizePhone(phone);
        if (normalized is null)
            return new WhatsAppSendResult(false, "رقم الجوال غير صالح");

        try
        {
            var url = $"https://api.ultramsg.com/{_options.InstanceId}/messages/chat";
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["token"] = _options.Token,
                ["to"] = normalized,
                ["body"] = message
            });

            using var response = await _http.PostAsync(url, form, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("UltraMsg failed {Status}", response.StatusCode);
                return new WhatsAppSendResult(false, $"فشل الإرسال ({(int)response.StatusCode})");
            }

            using var json = JsonDocument.Parse(body);
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("sent", out var sent) ||
                !(sent.ValueKind == JsonValueKind.True || (sent.ValueKind == JsonValueKind.String && sent.GetString() == "true")))
                return new WhatsAppSendResult(false, "لم يقبل مزود الواتساب الرسالة");
            _logger.LogInformation("UltraMsg accepted message");
            return new WhatsAppSendResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError("UltraMsg failed with {ErrorType}", ex.GetType().Name);
            return new WhatsAppSendResult(false, "تعذّر الاتصال بمزود الواتساب");
        }
    }

    private string? NormalizePhone(string phone)
    {
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        if (string.IsNullOrEmpty(digits)) return null;

        if (digits.StartsWith("00")) digits = digits[2..];
        if (digits.StartsWith('0')) digits = _options.DefaultCountryCode + digits[1..];
        if (digits.Length < 9 || digits.Length > 15) return null;
        return digits;
    }
}
