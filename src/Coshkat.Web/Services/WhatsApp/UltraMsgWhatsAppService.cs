using Microsoft.Extensions.Options;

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
            _logger.LogInformation("WhatsApp disabled — skipping send to {Phone}", phone);
            return new WhatsAppSendResult(false, "WhatsApp غير مفعّل");
        }

        if (string.IsNullOrWhiteSpace(_options.InstanceId) || string.IsNullOrWhiteSpace(_options.Token))
            return new WhatsAppSendResult(false, "بيانات UltraMsg غير مُعدّة");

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

            var response = await _http.PostAsync(url, form, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("UltraMsg failed {Status}: {Body}", response.StatusCode, body);
                return new WhatsAppSendResult(false, $"فشل الإرسال ({(int)response.StatusCode})");
            }

            _logger.LogInformation("UltraMsg sent to {Phone}", normalized);
            return new WhatsAppSendResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UltraMsg exception sending to {Phone}", normalized);
            return new WhatsAppSendResult(false, ex.Message);
        }
    }

    private string? NormalizePhone(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (string.IsNullOrEmpty(digits)) return null;

        if (digits.StartsWith("00")) digits = digits[2..];
        if (digits.StartsWith('0')) digits = _options.DefaultCountryCode + digits[1..];
        if (digits.Length < 9) return null;
        return digits;
    }
}
