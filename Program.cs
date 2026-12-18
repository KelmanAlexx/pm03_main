using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Components.Authorization;
using VentilationService.Components;
using VentilationService.Services;
using VentilationService.Models;

namespace VentilationService
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddRazorComponents()
                .AddInteractiveServerComponents();

            builder.Services.AddCascadingAuthenticationState();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.Name = "VentilationService.Auth";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.LoginPath = "/login";
                    options.AccessDeniedPath = "/denied";
                    options.SlidingExpiration = true;
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                });

            builder.Services.AddAuthorization();
            builder.Services.AddAntiforgery();

            string connectionString = builder.Configuration.GetConnectionString("Postgres") ?? "";
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new Exception("Не задана строка подключения ConnectionStrings:Postgres в appsettings.json.");
            }

            DBHelper.connectionString = connectionString;

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseAntiforgery();

            app.MapPost("/login", async (HttpContext context,
                [FromForm] string username,
                [FromForm] string password,
                [FromForm] string? returnUrl) =>
            {
                username = username.Trim();
                var user = await AuthService.AuthenticateAsync(username, password);

                if (user == null)
                {
                    return Results.Redirect("/login?error=1");
                }

                List<Claim> claims = new List<Claim>();
                claims.Add(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));
                claims.Add(new Claim(ClaimTypes.Name, user.FullName));
                claims.Add(new Claim("username", user.Username));
                claims.Add(new Claim(ClaimTypes.Role, user.Role));

                ClaimsIdentity identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                ClaimsPrincipal principal = new ClaimsPrincipal(identity);
                await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

                if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/") || returnUrl.StartsWith("//"))
                {
                    returnUrl = "/";
                }

                await AuthService.WriteAuditAsync(user.Username, "Вход в систему", "Пользователи", "Успешная авторизация");
                return Results.Redirect(returnUrl);
            });

            app.MapGet("/logout", async (HttpContext context) =>
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.Redirect("/login?logout=1");
            });

            app.MapGet("/export/equipment.csv", async (HttpContext context) =>
            {
                if (context.User.Identity == null || context.User.Identity.IsAuthenticated == false)
                {
                    return (IResult)Results.Unauthorized();
                }

                List<EquipmentRow> rows = await DBHelper.GetEquipmentAsync("", false);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("ID;ID объекта;Объект;Оборудование;Тип;Производитель;Модель;Серийный номер;Монтаж;Гарантия до;Последнее ТО;Следующее ТО;Статус;Примечание");

                foreach (var item in rows)
                {
                    sb.Append(item.Id).Append(';');
                    sb.Append(item.ObjectId).Append(';');
                    sb.Append(Csv(item.ObjectName)).Append(';');
                    sb.Append(Csv(item.Name)).Append(';');
                    sb.Append(Csv(item.EquipmentType)).Append(';');
                    sb.Append(Csv(item.Manufacturer)).Append(';');
                    sb.Append(Csv(item.Model)).Append(';');
                    sb.Append(Csv(item.SerialNumber)).Append(';');
                    sb.Append(item.InstallationDate.HasValue ? item.InstallationDate.Value.ToString("dd.MM.yyyy") : "").Append(';');
                    sb.Append(item.WarrantyUntil.HasValue ? item.WarrantyUntil.Value.ToString("dd.MM.yyyy") : "").Append(';');
                    sb.Append(item.LastServiceDate.HasValue ? item.LastServiceDate.Value.ToString("dd.MM.yyyy") : "").Append(';');
                    sb.Append(item.NextServiceDate.HasValue ? item.NextServiceDate.Value.ToString("dd.MM.yyyy") : "").Append(';');
                    sb.Append(Csv(item.Status)).Append(';');
                    sb.Append(Csv(item.Notes));
                    sb.AppendLine();
                }

                string username = context.User.Identity?.Name ?? "unknown";
                await DBHelper.WriteAuditAsync(username, "Экспорт CSV", "Оборудование", "Выгружено записей: " + rows.Count);
                byte[] file = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
                return Results.File(file, "text/csv; charset=utf-8", "equipment.csv");
            });

            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode();

            app.Run();
        }

        private static string Csv(string? value)
        {
            return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
        }
    }
}
