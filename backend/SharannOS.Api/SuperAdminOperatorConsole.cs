using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace SharannOS.Api;

// Optional interactive console in the API process. It is never an HTTP endpoint.
public static class SuperAdminOperatorConsole
{
    public static void Start(WebApplication app)
    {
        if (Console.IsInputRedirected)
            throw new InvalidOperationException("The operator console requires a local interactive terminal.");
        _ = Task.Run(() => RunAsync(app));
    }
    private static async Task RunAsync(WebApplication app)
    {
        var operatorName = OperatingSystem.IsWindows()
            ? WindowsIdentity.GetCurrent().Name : Environment.UserName;
        Console.WriteLine("SharannOS operator console: bootstrap, activate, deactivate, reset-mfa, quit-console");
        while (!app.Lifetime.ApplicationStopping.IsCancellationRequested)
        {
            Console.Write("operator> ");
            var command = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (command is null or "quit-console") return;
            try
            {
                using var scope = app.Services.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<SuperAdminProvisioner>();
                if (command == "bootstrap")
                {
                    Console.Write("Email: "); var email = Console.ReadLine() ?? "";
                    Console.Write("Display name: "); var name = Console.ReadLine() ?? "";
                    var password = ReadPassword("Password: ");
                    var repeat = ReadPassword("Repeat password: ");
                    if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(password),
                        Encoding.UTF8.GetBytes(repeat))) { Console.WriteLine("Passwords did not match."); continue; }
                    var id = await service.ProvisionInitialAsync(operatorName, email, name, password);
                    Console.WriteLine($"Initial Super Admin account ID: {id}. TOTP enrollment is required at login.");
                }
                else if (command is "activate" or "deactivate" or "reset-mfa")
                {
                    Console.Write("Super Admin account ID: ");
                    if (!Guid.TryParse(Console.ReadLine(), out var id)) { Console.WriteLine("Invalid account ID."); continue; }
                    if (command == "reset-mfa") await service.ResetMfaAsync(operatorName, id);
                    else await service.SetActiveAsync(operatorName, id, command == "activate");
                    Console.WriteLine("Operator action recorded.");
                }
                else Console.WriteLine("Unknown operator command.");
            }
            catch (Exception error)
            {
                // Do not print request values, passwords, MFA secrets or recovery codes.
                Console.WriteLine($"Operator action failed: {error.GetType().Name}.");
            }
        }
    }
    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return value.ToString(); }
            if (key.Key == ConsoleKey.Backspace && value.Length > 0) { value.Length--; continue; }
            if (!char.IsControl(key.KeyChar)) value.Append(key.KeyChar);
        }
    }
}
