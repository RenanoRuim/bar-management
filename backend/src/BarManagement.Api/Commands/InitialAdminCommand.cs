using BarManagement.Api.Security;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace BarManagement.Api.Commands;

public static class InitialAdminCommand
{
    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        if ((await userManager.GetUsersInRoleAsync(RoleNames.Admin)).Count > 0)
        {
            throw new InvalidOperationException(
                "Já existe um administrador. O comando de criação inicial só pode ser usado uma vez.");
        }

        await EnsureRoleAsync(roleManager, RoleNames.Admin);
        await EnsureRoleAsync(roleManager, RoleNames.Employee);

        Console.Write("E-mail do administrador: ");
        var email = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new InvalidOperationException("O e-mail é obrigatório.");
        }

        Console.Write("Senha do administrador: ");
        var password = ReadSecret();
        Console.WriteLine();
        Console.Write("Confirme a senha: ");
        var confirmation = ReadSecret();
        Console.WriteLine();

        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("As senhas não coincidem.");
        }

        var user = new ApplicationUser { Email = email, UserName = email };
        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Não foi possível criar o administrador: " +
                string.Join("; ", createResult.Errors.Select(error => error.Description)));
        }

        var roleResult = await userManager.AddToRoleAsync(user, RoleNames.Admin);
        if (!roleResult.Succeeded)
        {
            var cleanup = await userManager.DeleteAsync(user);
            throw new InvalidOperationException(
                "Não foi possível atribuir o papel Admin. " +
                $"A limpeza da conta {(cleanup.Succeeded ? "foi concluída" : "falhou")}: " +
                string.Join("; ", roleResult.Errors.Select(error => error.Description)));
        }

        Console.WriteLine($"Administrador criado: {email}");
    }

    private static async Task EnsureRoleAsync(
        RoleManager<IdentityRole<Guid>> roleManager,
        string role)
    {
        if (await roleManager.RoleExistsAsync(role))
        {
            return;
        }

        var result = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Não foi possível criar o papel {role}: " +
                string.Join("; ", result.Errors.Select(error => error.Description)));
        }
    }

    private static string ReadSecret()
    {
        var value = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                return value.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Length > 0)
                {
                    value.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                value.Append(key.KeyChar);
            }
        }
    }
}
