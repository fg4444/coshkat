using System.Security.Cryptography;
using System.Text.Json;
using Coshkat.Infrastructure;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

if (args.Length != 2 || args[0] != "rotate-defaults")
    throw new ArgumentException("Usage: rotate-defaults <workspace path>; reads .local/legacy-seed.json and writes .local/rotated-credentials.json");
var root = Path.GetFullPath(args[1]);
var legacyPath = Path.Combine(root, ".local", "legacy-seed.json");
var output = Path.Combine(root, ".local", "rotated-credentials.json");
if (File.Exists(output)) throw new InvalidOperationException("Credential output already exists; refusing to overwrite it.");
using var legacy = JsonDocument.Parse(await File.ReadAllTextAsync(legacyPath));
var defaults = legacy.RootElement.GetProperty("Seed").EnumerateObject()
    .Where(p => p.Name.EndsWith("Password", StringComparison.Ordinal))
    .Select(p => p.Value.GetString()).Where(p => !string.IsNullOrEmpty(p)).ToArray();
var config = new ConfigurationBuilder().AddJsonFile(Path.Combine(root, "src", "Coshkat.Web", "appsettings.json"))
    .AddEnvironmentVariables().Build();
var collection = new ServiceCollection();
collection.AddSingleton<IConfiguration>(config);
collection.AddLogging();
collection.AddHttpContextAccessor();
collection.AddDataProtection();
collection.AddInfrastructure(config);
using var services = collection.BuildServiceProvider();
using var scope = services.CreateScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
await using var transaction = await DatabaseWriteLock.BeginAsync(db);
var rotated = new List<object>();
foreach (var user in await db.Users.ToListAsync())
{
    if (user.PasswordHash is null || !defaults.Any(password => users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password!) != PasswordVerificationResult.Failed))
        continue;
    var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)) + "a!";
    var token = await users.GeneratePasswordResetTokenAsync(user);
    var result = await users.ResetPasswordAsync(user, token, password);
    if (!result.Succeeded) throw new InvalidOperationException(string.Join(";", result.Errors.Select(e => e.Code)));
    rotated.Add(new { user.Email, Password = password });
}
// Write recovery information before committing; never log the passwords.
await File.WriteAllTextAsync(output, JsonSerializer.Serialize(rotated, new JsonSerializerOptions { WriteIndented = true }));
if (transaction is not null) await transaction.CommitAsync();
Console.WriteLine($"Rotated {rotated.Count} accounts. Credentials saved locally: {output}");
