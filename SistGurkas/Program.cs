using SistGurkas.Services.Estructura;
using SistGurkas.Services.OpenAI;
using SistGurkas.Services.Comercial;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using SistGurkas.Services.Seguridad;

var builder = WebApplication.CreateBuilder(args);
// Configuración independiente: no reemplaza appsettings.json ni sus secretos.
builder.Configuration.AddJsonFile("appsettings.Sesiones.json", optional: true, reloadOnChange: true);
const long maxUploadSize = 100L * 1024 * 1024;
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = maxUploadSize);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = maxUploadSize);
builder.Services.AddControllersWithViews(options => options.Filters.Add<PermisosMvcFilter>());
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<SesionInactividadService>();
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
        // La cookie conserva su configuración; el servidor controla la inactividad por sesión.
        options.Events.OnSigningIn = context =>
        {
            var sesiones = context.HttpContext.RequestServices.GetRequiredService<SesionInactividadService>();
            sesiones.Revocar(context.HttpContext.User);
            sesiones.Iniciar(context.Principal ?? throw new InvalidOperationException("Identidad de sesión no disponible."));
            return Task.CompletedTask;
        };
        options.Events.OnValidatePrincipal = async context =>
        {
            var sesiones = context.HttpContext.RequestServices.GetRequiredService<SesionInactividadService>();
            if (sesiones.Consultar(context.Principal) is null)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
        options.Events.OnSigningOut = context =>
        {
            context.HttpContext.RequestServices.GetRequiredService<SesionInactividadService>()
                .Revocar(context.HttpContext.User);
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization(options =>
{
    // Protect every MVC endpoint by default. Login action is explicitly AllowAnonymous.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
builder.Services.AddScoped<SeguridadAuthService>();
builder.Services.AddSingleton<GeolocalizacionService>();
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
