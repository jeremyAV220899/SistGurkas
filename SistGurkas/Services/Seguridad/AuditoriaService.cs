using System;
using System.Data;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace SistGurkas.Services.Seguridad;

// Metadatos observados/estimados; no almacenar encabezados crudos ni credenciales.
public sealed record ContextoAuditoria(string? IP, string? Pais, string? Departamento,
    string? Ciudad, string? Navegador, string? SistemaOperativo, string? Dispositivo);

public static class AuditoriaService
{
    public static ContextoAuditoria Capturar(HttpContext http)
    {
        var direccion = http.Connection.RemoteIpAddress;
        if (direccion?.IsIPv4MappedToIPv6 == true) direccion = direccion.MapToIPv4();
        var ip = direccion?.ToString();
        if (ip?.Length > 45) ip = null;
        var ua = http.Request.Headers["User-Agent"].ToString();
        // Entrada no confiable. Limitar análisis y guardar solamente etiquetas conocidas.
        if (ua.Length > 2048) ua = ua.Substring(0, 2048);
        bool Contiene(string valor) => ua.Contains(valor, StringComparison.OrdinalIgnoreCase);
        bool bot = Contiene("bot") || Contiene("crawler") || Contiene("spider") || Contiene("headless");
        string? navegador = bot ? "Automatizado (estimado)"
            : Contiene("Edg/") || Contiene("EdgA/") || Contiene("EdgiOS/") || Contiene("Edge/") ? "Microsoft Edge"
            : Contiene("OPR/") || Contiene("Opera/") || Contiene("OPiOS/") ? "Opera"
            : Contiene("SamsungBrowser/") ? "Samsung Internet"
            : Contiene("Firefox/") || Contiene("FxiOS/") ? "Mozilla Firefox"
            : Contiene("Chrome/") || Contiene("CriOS/") ? "Google Chrome (o Chromium)"
            : Contiene("Safari/") && Contiene("Version/") ? "Safari"
            : Contiene("Trident/") || Contiene("MSIE ") ? "Internet Explorer"
            : null;
        bool ios = Contiene("iPhone") || Contiene("iPad") || Contiene("iPod");
        bool android = Contiene("Android");
        string? so = ios ? "iOS/iPadOS" : android ? "Android"
            : Contiene("CrOS") ? "ChromeOS" : Contiene("Windows") ? "Windows"
            : Contiene("Macintosh") || Contiene("Mac OS X") ? "macOS (o iPadOS)"
            : Contiene("Linux") ? "Linux" : null;
        string? dispositivo = bot ? "Automatizado (estimado)"
            : Contiene("iPad") || Contiene("Tablet") || (android && !Contiene("Mobile")) ? "Tableta (estimado)"
            : Contiene("iPhone") || Contiene("iPod") || Contiene("Mobile") ? "Móvil (estimado)"
            : so is "Windows" or "Linux" or "ChromeOS" or "macOS (o iPadOS)" ? "Computadora (estimado)" : null;
        // Solo consultar la dirección HTTP observada, nunca la IP del servidor ni cabeceras sin validar.
        var geo = http.RequestServices.GetService<GeolocalizacionService>()?.Consultar(direccion);
        return new ContextoAuditoria(ip, geo?.Pais, geo?.Departamento, geo?.Ciudad, navegador, so, dispositivo);
    }

    internal static void AgregarParametros(SqlCommand cmd, ContextoAuditoria? contexto)
    {
        void Texto(string nombre, int longitud, string? valor)
        {
            cmd.Parameters.Add(nombre, SqlDbType.NVarChar, longitud).Value =
                string.IsNullOrEmpty(valor) ? DBNull.Value : (object)valor.Substring(0, Math.Min(valor.Length, longitud));
        }
        Texto("@IP", 45, contexto?.IP);
        Texto("@Pais", 100, contexto?.Pais);
        Texto("@Departamento", 100, contexto?.Departamento);
        Texto("@Ciudad", 100, contexto?.Ciudad);
        Texto("@Navegador", 100, contexto?.Navegador);
        Texto("@SistemaOperativo", 100, contexto?.SistemaOperativo);
        Texto("@Dispositivo", 100, contexto?.Dispositivo);
    }

    internal static async Task RegistrarSesionAsync(string cs, string evento, int? idUsuario, ContextoAuditoria? contexto)
    {
        await using var cn = new SqlConnection(cs);
        await using var cmd = new SqlCommand("dbo.SP_USUARIO_AUDITORIA_SESION_V11", cn)
        { CommandType = CommandType.StoredProcedure, CommandTimeout = 5 };
        cmd.Parameters.Add("@Evento", SqlDbType.NVarChar, 80).Value = evento;
        cmd.Parameters.Add("@IdUsuario", SqlDbType.Int).Value = (object?)idUsuario ?? DBNull.Value;
        AgregarParametros(cmd, contexto);
        await cn.OpenAsync();
        await cmd.ExecuteNonQueryAsync();
    }
}
