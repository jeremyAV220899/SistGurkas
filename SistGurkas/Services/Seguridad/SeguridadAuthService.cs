using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;
using Microsoft.Extensions.Logging;

namespace SistGurkas.Services.Seguridad;

public sealed class SeguridadAuthService(IConfiguration config, ILogger<SeguridadAuthService>? logger = null)
{
    private string Cs => config.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Falta ConnectionStrings:SistGurkas.");
    private readonly PasswordHasher<AuthUser> _hasher = new();

    // V12: alta administrativa con el mismo hasher que Bootstrap y AutenticarAsync.
    public string GenerarHashParaAlta(string usuario, string clave)
    {
        if (string.IsNullOrWhiteSpace(usuario) || clave is null || clave.Length < 12 || clave.Length > 128 || string.IsNullOrWhiteSpace(clave))
            throw new ArgumentException("Datos de alta inválidos.");
        return _hasher.HashPassword(new AuthUser { Usuario = usuario.Trim() }, clave);
    }

    public bool VerificarClaveActual(string usuario, string hash, string clave)
    {
        return _hasher.VerifyHashedPassword(new AuthUser { Usuario = usuario }, hash, clave)
            != PasswordVerificationResult.Failed;
    }

    public async Task<bool> BootstrapDisponibleAsync()
    {
        await using var cn = new SqlConnection(Cs);
        await using var cmd = new SqlCommand("dbo.SP_SEGURIDAD_BOOTSTRAP_ESTADO", cn) { CommandType = CommandType.StoredProcedure };
        await cn.OpenAsync();
        var result = await cmd.ExecuteScalarAsync();
        return result is not null && result != DBNull.Value && Convert.ToBoolean(result);
    }

    public async Task<int> CrearPrimerAdministradorAsync(string usuario, string correo, string nombres, string apellidos, string clave, string? ip)
    {
        var provisional = new AuthUser { Usuario = usuario.Trim() };
        var hash = _hasher.HashPassword(provisional, clave);

        await using var cn = new SqlConnection(Cs);
        await using var cmd = new SqlCommand("dbo.SP_SEGURIDAD_BOOTSTRAP_ADMIN", cn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add("@Usuario", SqlDbType.NVarChar, 80).Value = usuario.Trim();
        cmd.Parameters.Add("@Correo", SqlDbType.NVarChar, 180).Value = correo.Trim();
        cmd.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 500).Value = hash;
        cmd.Parameters.Add("@Nombres", SqlDbType.NVarChar, 150).Value = nombres.Trim();
        cmd.Parameters.Add("@Apellidos", SqlDbType.NVarChar, 150).Value = apellidos.Trim();
        cmd.Parameters.Add("@IP", SqlDbType.NVarChar, 45).Value = (object?)ip ?? DBNull.Value;
        await cn.OpenAsync();
        var id = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(id);
    }

    public async Task<AuthResult> AutenticarAsync(string usuario, string clave, ContextoAuditoria? contexto = null)
    {
        await using var cn = new SqlConnection(Cs);
        await using var cmd = new SqlCommand("dbo.SP_USUARIO_LOGIN_LOOKUP", cn) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add("@Usuario", SqlDbType.NVarChar, 180).Value = usuario.Trim();
        await cn.OpenAsync();
        await using var rd = await cmd.ExecuteReaderAsync();
        AuthUser? user = null;
        var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var permisos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (await rd.ReadAsync())
        {
            user ??= new AuthUser
            {
                Id = rd.GetInt32(rd.GetOrdinal("IdUsuario")),
                Usuario = rd.GetString(rd.GetOrdinal("Usuario")),
                Hash = rd.GetString(rd.GetOrdinal("PasswordHash")),
                Estado = rd.GetBoolean(rd.GetOrdinal("Estado")),
                Bloqueado = rd.GetBoolean(rd.GetOrdinal("Bloqueado")),
                Nombre = (rd["Nombres"] as string ?? "") + " " + (rd["Apellidos"] as string ?? ""),
                DebeCambiarClave = rd.GetBoolean(rd.GetOrdinal("DebeCambiarClave"))
            };
            if (rd["RolCodigo"] is not DBNull) roles.Add((string)rd["RolCodigo"]);
            if (rd["PermisoCodigo"] is not DBNull) permisos.Add((string)rd["PermisoCodigo"]);
        }
        // El lector ya no es necesario; liberar la conexión antes de las escrituras.
        await rd.DisposeAsync();
        await cn.CloseAsync();
        if (user is null)
        {
            await RegistrarSesionAsync("LOGIN_FALLIDO", null, contexto);
            return AuthResult.Fail("Usuario o contraseña incorrectos.");
        }
        if (!user.Estado)
        {
            await RegistrarSesionAsync("LOGIN_FALLIDO", user.Id, contexto);
            return AuthResult.Fail("La cuenta está desactivada. Contacta al administrador.");
        }
        if (user.Bloqueado)
        {
            await RegistrarSesionAsync("LOGIN_FALLIDO", user.Id, contexto);
            return AuthResult.Fail("La cuenta está bloqueada. Contacta al administrador.");
        }
        var verification = _hasher.VerifyHashedPassword(user, user.Hash, clave);
        if (verification == PasswordVerificationResult.Failed)
        {
            await EjecutarAsync("dbo.SP_USUARIO_LOGIN_INTENTO_FALLIDO", contexto, ("@IdUsuario", user.Id), ("@MaxIntentos", 5));
            return AuthResult.Fail("Usuario o contraseña incorrectos.");
        }
        await EjecutarAsync("dbo.SP_USUARIO_LOGIN_EXITO", contexto, ("@IdUsuario", user.Id));
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Usuario),
            new("display_name", user.Nombre.Trim()),
            new("must_change_password", user.DebeCambiarClave.ToString().ToLowerInvariant()),
            new("sistgurkas_credential_stamp", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.Unicode.GetBytes(user.Hash))))
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        claims.AddRange(permisos.Select(p => new Claim("permission", p)));
        return AuthResult.Success(claims);
    }

    // Eventos adicionales: un fallo de auditoría no debe impedir el ingreso/cierre.
    public async Task RegistrarSesionAsync(string evento, int? idUsuario, ContextoAuditoria? contexto)
    {
        try
        {
            await AuditoriaService.RegistrarSesionAsync(Cs, evento, idUsuario, contexto);
        }
        catch (Exception ex)
        {
            // No escribir mensajes SQL, credenciales, IP ni User-Agent en el log técnico.
            logger?.LogWarning("No se pudo registrar auditoría de sesión {Evento}. Tipo={Tipo}; CodigoSQL={CodigoSQL}.",
                evento, ex.GetType().Name, (ex as SqlException)?.Number);
        }
    }

    private async Task EjecutarAsync(string sp, ContextoAuditoria? contexto, params (string Name, object Value)[] parameters)
    {
        await using var cn = new SqlConnection(Cs);
        await using var cmd = new SqlCommand(sp, cn) { CommandType = CommandType.StoredProcedure };
        foreach (var p in parameters) cmd.Parameters.Add(p.Name, SqlDbType.Int).Value = p.Value;
        AuditoriaService.AgregarParametros(cmd, contexto);
        await cn.OpenAsync();
        await cmd.ExecuteNonQueryAsync();
    }
    private sealed class AuthUser { public int Id; public string Usuario=""; public string Hash=""; public bool Estado; public bool Bloqueado; public string Nombre=""; public bool DebeCambiarClave; }
}
public sealed record AuthResult(bool Ok, string Message, IReadOnlyList<Claim> Claims)
{
    public static AuthResult Fail(string message) => new(false, message, Array.Empty<Claim>());
    public static AuthResult Success(IReadOnlyList<Claim> claims) => new(true, "", claims);
}
