using System;
using System.Data;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using SistGurkas.Models.Configuracion.Reclutamiento;
namespace SistGurkas.Controllers;
public abstract class CatalogosConfiguracionBase : Controller {
 private readonly IConfiguration config;
 protected CatalogosConfiguracionBase(IConfiguration config) => this.config=config;
 protected SqlConnection Conexion() => new(config.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Configura la conexión SistGurkas."));
 protected static void Param(SqlCommand c,string n,SqlDbType t,object v,int size=0) {
  var p=size>0?c.Parameters.Add(n,t,size):c.Parameters.Add(n,t); p.Value=v;
 }
 protected async Task<CatalogosConfiguracionViewModel> Cargar(string? buscar=null,string? estado=null,int idArea=0) {
  var m=new CatalogosConfiguracionViewModel{Buscar=buscar?.Trim()??"",Estado=estado??"todos",IdArea=idArea};
  using var cn=Conexion(); await cn.OpenAsync(); using var c=cn.CreateCommand();
  c.CommandText=@"SELECT a.IdArea,a.CodArea,a.NombreArea,a.Activo,a.Disponible,(SELECT COUNT(*) FROM dbo.Puesto p WHERE p.IdArea=a.IdArea) FROM dbo.Area a ORDER BY a.NombreArea;
 SELECT p.IdPuesto,p.IdArea,p.CodPuesto,p.NombrePuesto,a.NombreArea,p.Activo,a.Activo,p.Disponible,a.Disponible FROM dbo.Puesto p JOIN dbo.Area a ON a.IdArea=p.IdArea ORDER BY a.NombreArea,p.NombrePuesto;";
  using var r=await c.ExecuteReaderAsync();
  while(await r.ReadAsync()) m.Areas.Add(new AreaCatalogo{IdArea=r.GetInt32(0),CodArea=r.GetString(1),NombreArea=r.GetString(2),Activo=r.GetBoolean(3),Disponible=r.GetBoolean(4),TotalPuestos=r.GetInt32(5)});
  await r.NextResultAsync();
  while(await r.ReadAsync()) m.Puestos.Add(new PuestoCatalogo{IdPuesto=r.GetInt32(0),IdArea=r.GetInt32(1),CodPuesto=r.GetString(2),NombrePuesto=r.GetString(3),NombreArea=r.GetString(4),Activo=r.GetBoolean(5),AreaActiva=r.GetBoolean(6),Disponible=r.GetBoolean(7),AreaDisponible=r.GetBoolean(8)});
  return m;
 }
 private bool EsAjax => string.Equals(Request.Headers["X-Requested-With"].ToString(), "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
 protected IActionResult Error(string mensaje) {
  if(EsAjax) return BadRequest(new { ok=false, mensaje });
  TempData["Error"]=mensaje;return RedirectToAction("Index");
 }
 protected async Task<IActionResult> GuardarCambio(string sql,int id=0,int area=0,string codigo="",string nombre="",bool valor=false) {
  using var cn=Conexion(); await cn.OpenAsync(); using var tx=cn.BeginTransaction(); using var c=cn.CreateCommand(); c.Transaction=tx;
  c.CommandText=@"DECLARE @lock int; EXEC @lock=sys.sp_getapplock @Resource=N'SistGurkas.RRHH.Catalogos',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000; IF @lock<0 THROW 51000,N'Catálogo ocupado. Intente nuevamente.',1; " + sql;
  Param(c,"@id",SqlDbType.Int,id); Param(c,"@area",SqlDbType.Int,area); Param(c,"@codigo",SqlDbType.NVarChar,codigo,20); Param(c,"@nombre",SqlDbType.NVarChar,nombre,200); Param(c,"@valor",SqlDbType.Bit,valor);
  try {await c.ExecuteNonQueryAsync(); await tx.CommitAsync(); if(EsAjax) return Json(new {ok=true,mensaje="Cambios guardados correctamente."}); TempData["Exito"]="Cambios guardados correctamente.";}
  catch(SqlException e) when(e.Number==51000 || e.Number==2601 || e.Number==2627) {await tx.RollbackAsync(); return Error(e.Number==51000?e.Message:"Ya existe un registro con ese código o nombre.");}
  return RedirectToAction("Index");
 }
}
