using SistGurkas.Services.Estructura;
using SistGurkas.Services.OpenAI;
using SistGurkas.Services.Comercial;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using SistGurkas.Services.Seguridad;

var builder = WebApplication.CreateBuilder(args);
const long maxUploadSize = 100L * 1024 * 1024;
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = maxUploadSize);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = maxUploadSize);
builder.Services.AddControllersWithViews();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Acceso/Index";
        options.LogoutPath = "/Acceso/Logout";
        options.AccessDeniedPath = "/Acceso/Index";
        options.Cookie.Name = "GurkasERP.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization(options =>
{
    // Protect every MVC endpoint by default. Login action is explicitly AllowAnonymous.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
builder.Services.AddScoped<SeguridadAuthService>();
builder.Services.AddHttpClient<IOpenAiTdrService, OpenAiTdrService>(c => c.Timeout = TimeSpan.FromMinutes(10));
builder.Services.AddScoped<IComercialKAMService, ComercialKAMService>();
builder.Services.AddScoped<IUnidadSedeService, UnidadSedeService>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseStaticFiles();
app.MapStaticAssets();
app.MapControllerRoute(name: "default", pattern: "{controller=Acceso}/{action=Index}/{id?}").WithStaticAssets();
app.Run();
