using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using MaxMind.GeoIP2;
using MaxMind.GeoIP2.Exceptions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace SistGurkas.Services.Seguridad;

public sealed record UbicacionIp(string? Pais, string? Departamento, string? Ciudad);

// Una instancia por aplicación. La consulta es local; no hay peticiones HTTP ni claves API.
public sealed class GeolocalizacionService : IDisposable
{
    private readonly Lazy<DatabaseReader?> _lector;
    private readonly ILogger<GeolocalizacionService> _logger;
    private int _avisoConsulta;

    public GeolocalizacionService(IWebHostEnvironment entorno, ILogger<GeolocalizacionService> logger)
    {
        _logger = logger;
        var ruta = Path.Combine(entorno.ContentRootPath, "App_Data", "GeoIP", "GeoLite2-City.mmdb");
        _lector = new Lazy<DatabaseReader?>(() => Abrir(ruta), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    private DatabaseReader? Abrir(string ruta)
    {
        try
        {
            if (!File.Exists(ruta))
            {
                _logger.LogWarning("GeoIP: falta GeoLite2-City.mmdb. La auditoría continuará sin ubicación. Reinicie después de instalar la base.");
                return null;
            }
            return new DatabaseReader(ruta);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("GeoIP: no se pudo abrir la base local. Tipo={Tipo}.", ex.GetType().Name);
            return null;
        }
    }

    public UbicacionIp? Consultar(IPAddress? ip)
    {
        if (ip is null) return null;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (!EsCandidataPublica(ip)) return null;
        try
        {
            var lector = _lector.Value;
            if (lector is null) return null;
            var respuesta = lector.City(ip.ToString());
            // La primera subdivisión corresponde al nivel regional más amplio.
            var region = respuesta.Subdivisions?.FirstOrDefault();
            string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
            var pais = respuesta.Country.Names.TryGetValue("es", out var paisEs) ? paisEs : respuesta.Country.Name;
            var ciudad = respuesta.City.Names.TryGetValue("es", out var ciudadEs) ? ciudadEs : respuesta.City.Name;
            var departamento = region is null ? null :
                region.Names.TryGetValue("es", out var regionEs) ? regionEs : region.Name;
            return new UbicacionIp(Texto(pais), Texto(departamento), Texto(ciudad));
        }
        catch (AddressNotFoundException)
        {
            return null; // Una IP pública no siempre está en la base.
        }
        catch (Exception ex)
        {
            // Sin IP, datos personales ni texto de excepciones en el log. No interrumpir el acceso.
            if (Interlocked.Exchange(ref _avisoConsulta, 1) == 0)
                _logger.LogWarning("GeoIP: consulta local no disponible. Tipo={Tipo}.", ex.GetType().Name);
            return null;
        }
    }

    // Filtro conservador de rangos no públicos/de uso especial; no prueba que una IP sea enrutable.
    internal static bool EsCandidataPublica(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return false;
        var b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return !(b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 192 && b[1] == 0 && (b[2] == 0 || b[2] == 2))
                || (b[0] == 192 && b[1] == 88 && b[2] == 99)
                || (b[0] == 198 && (b[1] == 18 || b[1] == 19))
                || (b[0] == 198 && b[1] == 51 && b[2] == 100)
                || (b[0] == 203 && b[1] == 0 && b[2] == 113));
        }
        if (ip.AddressFamily != AddressFamily.InterNetworkV6) return false;
        // Solo el espacio global unicast actual 2000::/3; excluir documentación y rangos especiales.
        return (b[0] & 0xE0) == 0x20
            && !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8)
            && !(b[0] == 0x20 && b[1] == 0x01 && b[2] < 2)
            && !(b[0] == 0x20 && b[1] == 0x02)
            && !(b[0] == 0x3F && b[1] == 0xFF && (b[2] & 0xF0) == 0);
    }

    public void Dispose()
    {
        if (_lector.IsValueCreated) _lector.Value?.Dispose();
    }
}
