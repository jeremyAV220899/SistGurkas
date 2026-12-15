using System.Data;
using Microsoft.Data.SqlClient;
using SistGurkas.Models.Estructura;
namespace SistGurkas.Services.Estructura;

public sealed class UnidadSedeService(IConfiguration cfg) : IUnidadSedeService
{
    private string Cs => cfg.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Falta ConnectionStrings:SistGurkas");
    private SqlConnection C() => new(Cs);
    private static string? S(SqlDataReader r, string n) => r[n] is DBNull ? null : Convert.ToString(r[n]);
    private static bool Has(SqlDataReader r, string n) { for (var i = 0; i < r.FieldCount; i++) if (string.Equals(r.GetName(i), n, StringComparison.OrdinalIgnoreCase)) return true; return false; }

    public async Task<List<UnidadVm>> Unidades()
    {
        var l = new List<UnidadVm>(); await using var c = C(); await c.OpenAsync();
        await using var cmd = new SqlCommand("dbo.sp_Unidad_Listar", c) { CommandType = CommandType.StoredProcedure };
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) l.Add(new() { IdUnidad=Convert.ToInt32(r["IdUnidad"]), CodigoUnidad=Convert.ToString(r["CodigoUnidad"]) ?? "", RazonSocial=S(r,"RazonSocial"), RucUnidad=S(r,"RucUnidad"), NombreComercial=S(r,"NombreComercial"), Direccion=S(r,"Direccion"), Contacto=S(r,"Contacto"), Telefono=S(r,"Telefono"), Celular=S(r,"Celular"), Correo=S(r,"Correo"), CantidadSedes=Convert.ToInt32(r["CantidadSedes"]), CantidadUbicaciones=Has(r,"CantidadUbicaciones") ? Convert.ToInt32(r["CantidadUbicaciones"]) : 0 });
        return l;
    }

    public async Task<List<SedeVm>> Sedes(string? codigoUnidad)
    {
        var l = new List<SedeVm>(); await using var c = C(); await c.OpenAsync();
        await using var cmd = new SqlCommand("dbo.sp_Sede_Listar", c) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.Add("@CodigoUnidad", SqlDbType.VarChar, 20).Value = (object?)codigoUnidad ?? DBNull.Value;
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) l.Add(new() { IdSede=Convert.ToInt32(r["IdSede"]), CodigoSede=Convert.ToString(r["CodigoSede"]) ?? "", NombreSede=S(r,"NombreSede"), CodigoUnidad=Convert.ToString(r["CodigoUnidad"]) ?? "", UnidadRazonSocial=S(r,"UnidadRazonSocial"), Direccion=S(r,"Direccion"), Contacto=S(r,"Contacto"), Correo=S(r,"Correo"), Celular=S(r,"Celular"), CantidadUbicaciones=Has(r,"CantidadUbicaciones") ? Convert.ToInt32(r["CantidadUbicaciones"]) : 0 });
        return l;
    }

    public async Task<List<UnidadOpcionVm>> UnidadesOpcion()
    {
        var l = new List<UnidadOpcionVm>(); await using var c=C(); await c.OpenAsync();
        await using var cmd=new SqlCommand("dbo.sp_Unidad_Opciones",c){CommandType=CommandType.StoredProcedure};
        await using var r=await cmd.ExecuteReaderAsync(); while(await r.ReadAsync()) l.Add(new(){CodigoUnidad=Convert.ToString(r["CodigoUnidad"])??"",RazonSocial=Convert.ToString(r["RazonSocial"])??""}); return l;
    }

    public async Task<int> CrearUnidad(UnidadCrearVm q)
    {
        await using var c=C(); await c.OpenAsync(); await using var cmd=new SqlCommand("dbo.sp_Unidad_Registrar",c){CommandType=CommandType.StoredProcedure};
        cmd.Parameters.Add("@RazonSocial",SqlDbType.VarChar,250).Value=q.RazonSocial.Trim();
        cmd.Parameters.Add("@RucUnidad",SqlDbType.VarChar,20).Value=(object?)q.RucUnidad??DBNull.Value;
        cmd.Parameters.Add("@NombreComercial",SqlDbType.VarChar,100).Value=(object?)q.NombreComercial??DBNull.Value;
        cmd.Parameters.Add("@Direccion",SqlDbType.VarChar,250).Value=(object?)q.Direccion??DBNull.Value;
        cmd.Parameters.Add("@Contacto",SqlDbType.VarChar,250).Value=(object?)q.Contacto??DBNull.Value;
        cmd.Parameters.Add("@Telefono",SqlDbType.VarChar,20).Value=(object?)q.Telefono??DBNull.Value;
        cmd.Parameters.Add("@Celular",SqlDbType.VarChar,20).Value=(object?)q.Celular??DBNull.Value;
        cmd.Parameters.Add("@Correo",SqlDbType.VarChar,100).Value=(object?)q.Correo??DBNull.Value;
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task<int> CrearSede(SedeCrearVm q)
    {
        await using var c=C(); await c.OpenAsync(); await using var cmd=new SqlCommand("dbo.sp_Sede_Registrar",c){CommandType=CommandType.StoredProcedure};
        cmd.Parameters.Add("@NombreSede",SqlDbType.VarChar,250).Value=q.NombreSede.Trim();
        cmd.Parameters.Add("@CodigoUnidad",SqlDbType.VarChar,20).Value=q.CodigoUnidad;
        cmd.Parameters.Add("@Direccion",SqlDbType.VarChar,250).Value=(object?)q.Direccion??DBNull.Value;
        cmd.Parameters.Add("@Contacto",SqlDbType.VarChar,250).Value=(object?)q.Contacto??DBNull.Value;
        cmd.Parameters.Add("@Correo",SqlDbType.VarChar,100).Value=(object?)q.Correo??DBNull.Value;
        cmd.Parameters.Add("@Celular",SqlDbType.VarChar,20).Value=(object?)q.Celular??DBNull.Value;
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }


    public async Task EditarUnidad(UnidadEditarVm q)
    {
        await using var c=C(); await c.OpenAsync();
        await using var cmd=new SqlCommand("dbo.sp_Unidad_Actualizar",c){CommandType=CommandType.StoredProcedure};
        cmd.Parameters.Add("@IdUnidad",SqlDbType.Int).Value=q.IdUnidad;
        cmd.Parameters.Add("@RazonSocial",SqlDbType.VarChar,250).Value=q.RazonSocial.Trim();
        cmd.Parameters.Add("@RucUnidad",SqlDbType.VarChar,20).Value=(object?)q.RucUnidad??DBNull.Value;
        cmd.Parameters.Add("@NombreComercial",SqlDbType.VarChar,100).Value=(object?)q.NombreComercial??DBNull.Value;
        cmd.Parameters.Add("@Direccion",SqlDbType.VarChar,250).Value=(object?)q.Direccion??DBNull.Value;
        cmd.Parameters.Add("@Contacto",SqlDbType.VarChar,250).Value=(object?)q.Contacto??DBNull.Value;
        cmd.Parameters.Add("@Telefono",SqlDbType.VarChar,20).Value=(object?)q.Telefono??DBNull.Value;
        cmd.Parameters.Add("@Celular",SqlDbType.VarChar,20).Value=(object?)q.Celular??DBNull.Value;
        cmd.Parameters.Add("@Correo",SqlDbType.VarChar,100).Value=(object?)q.Correo??DBNull.Value;
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task EditarSede(SedeEditarVm q)
    {
        await using var c=C(); await c.OpenAsync();
        await using var cmd=new SqlCommand("dbo.sp_Sede_Actualizar",c){CommandType=CommandType.StoredProcedure};
        cmd.Parameters.Add("@IdSede",SqlDbType.Int).Value=q.IdSede;
        cmd.Parameters.Add("@NombreSede",SqlDbType.VarChar,250).Value=q.NombreSede.Trim();
        cmd.Parameters.Add("@CodigoUnidad",SqlDbType.VarChar,20).Value=q.CodigoUnidad;
        cmd.Parameters.Add("@Direccion",SqlDbType.VarChar,250).Value=(object?)q.Direccion??DBNull.Value;
        cmd.Parameters.Add("@Contacto",SqlDbType.VarChar,250).Value=(object?)q.Contacto??DBNull.Value;
        cmd.Parameters.Add("@Correo",SqlDbType.VarChar,100).Value=(object?)q.Correo??DBNull.Value;
        cmd.Parameters.Add("@Celular",SqlDbType.VarChar,20).Value=(object?)q.Celular??DBNull.Value;
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task CambiarEstadoUbicacion(UbicacionGeoEstadoVm q)
    {
        await using var c=C(); await c.OpenAsync();
        await using var cmd=new SqlCommand("dbo.sp_UnidadSede_Geolocalizacion_CambiarEstado",c){CommandType=CommandType.StoredProcedure};
        cmd.Parameters.Add("@IdGeo",SqlDbType.BigInt).Value=q.IdGeo;
        cmd.Parameters.Add("@Activo",SqlDbType.Bit).Value=q.Activo;
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<UbicacionGeoVm>> Ubicaciones(string tipo,int id)
    {
        var l=new List<UbicacionGeoVm>(); await using var c=C(); await c.OpenAsync(); await using var cmd=new SqlCommand("dbo.sp_UnidadSede_Geolocalizacion_Listar",c){CommandType=CommandType.StoredProcedure};
        cmd.Parameters.Add("@TipoEntidad",SqlDbType.VarChar,10).Value=tipo; cmd.Parameters.Add("@IdEntidad",SqlDbType.Int).Value=id;
        await using var r=await cmd.ExecuteReaderAsync(); while(await r.ReadAsync()) l.Add(new(){IdGeo=Convert.ToInt64(r["IdGeo"]),TipoEntidad=Convert.ToString(r["TipoEntidad"])??"",IdEntidad=Convert.ToInt32(r["IdEntidad"]),CodigoEntidad=Convert.ToString(r["CodigoEntidad"])??"",Alias=Convert.ToString(r["Alias"])??"",Latitud=Convert.ToDouble(r["Latitud"]),Longitud=Convert.ToDouble(r["Longitud"]),RadioMetros=Convert.ToInt32(r["RadioMetros"]),Activo=Convert.ToBoolean(r["Activo"])}); return l;
    }

    public async Task<long> CrearUbicacion(UbicacionGeoCrearVm q)
    {
        await using var c=C(); await c.OpenAsync(); await using var cmd=new SqlCommand("dbo.sp_UnidadSede_Geolocalizacion_Registrar",c){CommandType=CommandType.StoredProcedure};
        cmd.Parameters.Add("@TipoEntidad",SqlDbType.VarChar,10).Value=q.TipoEntidad; cmd.Parameters.Add("@IdEntidad",SqlDbType.Int).Value=q.IdEntidad;
        // El procedimiento exige este parámetro, aunque obtiene el código real desde T_Unidad/T_Sede.
        cmd.Parameters.Add("@CodigoEntidad",SqlDbType.VarChar,20).Value=string.Empty;
        cmd.Parameters.Add("@Alias",SqlDbType.VarChar,500).Value=q.Alias.Trim(); cmd.Parameters.Add("@Latitud",SqlDbType.Float).Value=q.Latitud;
        cmd.Parameters.Add("@Longitud",SqlDbType.Float).Value=q.Longitud;
        cmd.Parameters.Add("@RadioMetros",SqlDbType.Int).Value=q.RadioMetros;
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }
}
