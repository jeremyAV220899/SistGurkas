using System;
using System.Data;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using SistGurkas.Models.RRHH.Personal.ListaNegra;
namespace SistGurkas.Controllers;
[Authorize]
[Route("RRHH/Personal/ListaNegra")]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public class ListaNegraController : Controller {
 private readonly string conexion;
 public ListaNegraController(IConfiguration config) => conexion = config.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Falta conexión SistGurkas");
 private async Task<ListaNegraViewModel> Cargar() {
  var m = new ListaNegraViewModel();
  using var cn = new SqlConnection(conexion); await cn.OpenAsync();
  using var cmd = new SqlCommand(@"SELECT LN.IdListaNegra,LN.ApellidosNombres,LN.TipoDocumento,LN.NumeroDocumento,LN.Celular,LN.IdEmpresa,LN.IdPuesto,LN.CodUnidad,LN.CodSede,LN.IdMotivoListaNegra,LN.Observaciones,LN.Activo,P.IdArea,P.NombrePuesto,A.NombreArea FROM dbo.ListaNegra LN INNER JOIN dbo.Puesto P ON P.IdPuesto=LN.IdPuesto INNER JOIN dbo.Area A ON A.IdArea=P.IdArea ORDER BY LN.IdListaNegra; SELECT IdMotivoListaNegra,NombreMotivo FROM dbo.MotivoListaNegra WHERE Activo=1 ORDER BY IdMotivoListaNegra; SELECT IdEmpresa,NombreEmpresa FROM dbo.Empresa WHERE IdEstado=1 ORDER BY NombreEmpresa; SELECT IdArea,NombreArea,Activo FROM dbo.Area ORDER BY NombreArea; SELECT IdPuesto,IdArea,NombrePuesto,Activo FROM dbo.Puesto ORDER BY NombrePuesto;",cn);
  using var r = await cmd.ExecuteReaderAsync();
  string? S(int i)=>r.IsDBNull(i)?null:r.GetString(i);
  int? I(int i)=>r.IsDBNull(i)?null:Convert.ToInt32(r.GetValue(i));
  while(await r.ReadAsync()) m.Registros.Add(new Incidencia{IdListaNegra=r.GetInt32(0),ApellidosNombres=r.GetString(1),TipoDocumento=S(2),NumeroDocumento=S(3),Celular=S(4),IdEmpresa=I(5),IdPuesto=r.GetInt32(6),IdArea=r.GetInt32(12),NombrePuesto=S(13),NombreArea=S(14),CodUnidad=S(7),CodSede=S(8),IdMotivoListaNegra=I(9),Observaciones=S(10),Activo=r.GetBoolean(11)});
  await r.NextResultAsync(); while(await r.ReadAsync()) m.Motivos.Add(new Opcion{Id=r.GetInt32(0),Nombre=r.GetString(1)});
  await r.NextResultAsync(); while(await r.ReadAsync()) m.Empresas.Add(new Opcion{Id=Convert.ToInt32(r.GetValue(0)),Nombre=r.GetString(1)});
  await r.NextResultAsync(); while(await r.ReadAsync()) m.Areas.Add(new AreaOpcion{Id=r.GetInt32(0),Nombre=r.GetString(1),Activo=r.GetBoolean(2)});
  await r.NextResultAsync(); while(await r.ReadAsync()) m.Puestos.Add(new PuestoOpcion{Id=r.GetInt32(0),IdArea=r.GetInt32(1),Nombre=r.GetString(2),Activo=r.GetBoolean(3)});
  return m;
 }
 [HttpGet("")][HttpGet("Index")] public async Task<IActionResult> Index()=>View("~/Views/RRHH/Personal/ListaNegra/Index.cshtml",await Cargar());
 [HttpGet("Datos")] public async Task<IActionResult> Datos()=>Json(await Cargar());
 [HttpPost("Guardar")][ValidateAntiForgeryToken]
 public async Task<IActionResult> Guardar(Incidencia m) {
  m.ApellidosNombres=m.ApellidosNombres?.Trim()??""; m.NumeroDocumento=m.NumeroDocumento?.Trim();
  if(!ModelState.IsValid || m.IdListaNegra<0 || m.ApellidosNombres.Length==0 || m.ApellidosNombres.Length>250 || m.IdPuesto<=0 || m.IdArea<=0 || string.IsNullOrWhiteSpace(m.Observaciones) || m.Observaciones.Length>4000 || !m.IdMotivoListaNegra.HasValue || (m.TipoDocumento!="DNI" && m.TipoDocumento!="CEX") || string.IsNullOrEmpty(m.NumeroDocumento) || !System.Text.RegularExpressions.Regex.IsMatch(m.NumeroDocumento,m.TipoDocumento=="DNI"?@"^[0-9]{8}$":@"^[A-Za-z0-9]{1,12}$") || (m.Celular?.Length??0)>15 || (m.CodUnidad?.Length??0)>50 || (m.CodSede?.Length??0)>50) return BadRequest(new{mensaje="Revise documento, motivo y detalle de los hechos."});
  try {
   using var cn=new SqlConnection(conexion); await cn.OpenAsync();
   using var cmd=new SqlCommand(@"IF NOT EXISTS(SELECT 1 FROM dbo.MotivoListaNegra WHERE IdMotivoListaNegra=@motivo AND Activo=1) THROW 51000,N'Motivo inválido.',1;
IF @empresa IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.Empresa WHERE IdEmpresa=@empresa AND IdEstado=1) THROW 51000,N'Empresa inválida.',1;
IF NOT EXISTS(SELECT 1 FROM dbo.Puesto P INNER JOIN dbo.Area A ON A.IdArea=P.IdArea WHERE P.IdPuesto=@puesto AND A.IdArea=@area AND ((P.Activo=1 AND A.Activo=1) OR EXISTS(SELECT 1 FROM dbo.ListaNegra LN WHERE LN.IdListaNegra=@id AND LN.IdPuesto=P.IdPuesto))) THROW 51000,N'Área o puesto inválido.',1;
IF @id=0 INSERT dbo.ListaNegra(ApellidosNombres,TipoDocumento,NumeroDocumento,Celular,IdEmpresa,IdPuesto,CodUnidad,CodSede,IdMotivoListaNegra,Observaciones) VALUES(@nombre,@tipo,@doc,@cel,@empresa,@puesto,@unidad,@sede,@motivo,@obs);
ELSE BEGIN UPDATE dbo.ListaNegra SET ApellidosNombres=@nombre,TipoDocumento=@tipo,NumeroDocumento=@doc,Celular=@cel,IdEmpresa=@empresa,IdPuesto=@puesto,CodUnidad=@unidad,CodSede=@sede,IdMotivoListaNegra=@motivo,Observaciones=@obs,Activo=0 WHERE IdListaNegra=@id; IF @@ROWCOUNT=0 THROW 51000,N'Registro no encontrado.',1; END;",cn);
   void P(string n,SqlDbType t,int size,object? v){cmd.Parameters.Add(n,t,size).Value=v??DBNull.Value;}
   P("@id",SqlDbType.Int,4,m.IdListaNegra); P("@nombre",SqlDbType.NVarChar,250,m.ApellidosNombres); P("@tipo",SqlDbType.VarChar,3,m.TipoDocumento); P("@doc",SqlDbType.VarChar,12,m.NumeroDocumento); P("@cel",SqlDbType.VarChar,15,m.Celular); P("@empresa",SqlDbType.Int,4,m.IdEmpresa); P("@puesto",SqlDbType.Int,4,m.IdPuesto); P("@area",SqlDbType.Int,4,m.IdArea); P("@unidad",SqlDbType.VarChar,50,m.CodUnidad); P("@sede",SqlDbType.VarChar,50,m.CodSede); P("@motivo",SqlDbType.Int,4,m.IdMotivoListaNegra); P("@obs",SqlDbType.NVarChar,4000,m.Observaciones);
   await cmd.ExecuteNonQueryAsync(); return Json(new{mensaje="Registro guardado, pendiente de revisión."});
  } catch(SqlException ex) when(ex.Number==51000){return BadRequest(new{mensaje=ex.Message});} catch(SqlException){return StatusCode(500,new{mensaje="No se pudo guardar."});}
 }
 [HttpPost("Estado")][ValidateAntiForgeryToken] public async Task<IActionResult> Estado(int id,bool valor){
  using var cn=new SqlConnection(conexion); await cn.OpenAsync(); using var cmd=new SqlCommand("UPDATE dbo.ListaNegra SET Activo=@valor WHERE IdListaNegra=@id AND (@valor=0 OR (IdMotivoListaNegra IS NOT NULL AND TipoDocumento IS NOT NULL AND NumeroDocumento IS NOT NULL));",cn); cmd.Parameters.Add("@id",SqlDbType.Int).Value=id;cmd.Parameters.Add("@valor",SqlDbType.Bit).Value=valor;
  if(await cmd.ExecuteNonQueryAsync()==0)return BadRequest(new{mensaje="Complete y revise los datos antes de confirmar."});return Json(new{mensaje="Estado actualizado."});
 }
}
