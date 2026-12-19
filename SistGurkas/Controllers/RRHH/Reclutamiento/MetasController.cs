using System;
using System.Data;
using System.Security.Claims;
using SistGurkas.Services.Seguridad;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SistGurkas.Models.RRHH.Reclutamiento;
namespace SistGurkas.Controllers.RRHH.Reclutamiento
{
 [Authorize, Route("RRHH/Reclutamiento/Metas/[action]"), ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
 public sealed class MetasController:Controller {
  private readonly IConfiguration config; private readonly IWebHostEnvironment env; private readonly ILogger<MetasController> log;
  public MetasController(IConfiguration config,IWebHostEnvironment env,ILogger<MetasController> log){this.config=config;this.env=env;this.log=log;}
  private SqlConnection Conexion()=>new SqlConnection(config.GetConnectionString("SistGurkas")??throw new InvalidOperationException("Falta conexión SistGurkas."));
  private static DateTime Hoy()=>DateTime.UtcNow.AddHours(-5).Date;
  private static DateTime Mes(DateTime d)=>new DateTime(d.Year,d.Month,1);
  private static bool Fecha(string s,out DateTime d)=>DateTime.TryParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)&&d.Year>=1900&&d.Year<=9998;
  private static SqlCommand Cmd(SqlConnection c,SqlTransaction t,string sql,params (string,object)[] args){var cmd=new SqlCommand(sql,c,t);foreach(var a in args){var v=a.Item2;var p=cmd.Parameters.Add(a.Item1,v is int?SqlDbType.Int:v is bool?SqlDbType.Bit:v is DateTime?SqlDbType.Date:v is byte[]?SqlDbType.Binary:SqlDbType.NVarChar);if(v is byte[])p.Size=8;else if(p.SqlDbType==SqlDbType.NVarChar)p.Size=4000;p.Value=v??DBNull.Value;}return cmd;}
  private static async Task<int> Exec(SqlConnection c,SqlTransaction t,string sql,params (string,object)[] args){using var q=Cmd(c,t,sql,args);return await q.ExecuteNonQueryAsync();}
  private static async Task<object> Scalar(SqlConnection c,SqlTransaction t,string sql,params (string,object)[] args){using var q=Cmd(c,t,sql,args);return await q.ExecuteScalarAsync();}
  // V6: autorización por permisos vigentes, no por lista de usuarios de appsettings ni entorno de desarrollo.
  private async Task<int?> Admin(SqlConnection c,SqlTransaction t,params string[] requeridos){
   var permisos=await PermisosService.LeerAsync(c,t,User,HttpContext.RequestAborted);
   return permisos.Contains("RRHH.METAS.VER")&&requeridos.All(permisos.Contains)&&int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:(int?)null;
  }
  private static int? N(SqlDataReader r,int i)=>r.IsDBNull(i)?(int?)null:r.GetInt32(i);
  private static string S(SqlDataReader r,int i)=>r.IsDBNull(i)?"":r.GetString(i);
  private static string Dia(int? l,int? c,bool a,DateTime f)=>$"Llamadas: {l}; Citados: {c}; {(a?"Activa":"Inactiva")}; Desde: {f:dd/MM/yyyy}";
  private static string Mensual(int? m,bool a,DateTime f)=>$"Citados: {m}; {(a?"Activa":"Inactiva")}; Desde: {f:MM/yyyy}";
  private static bool Version(string s,byte[] b)=>s==Convert.ToBase64String(b);
  private bool EsAjax()=>Request.Headers["X-Requested-With"].ToString()=="XMLHttpRequest";
  private IActionResult Volver(string seccion,int id,string mensaje){if(EsAjax())return Json(new{ok=true,mensaje});TempData["MetasAviso"]=mensaje;return RedirectToAction(nameof(Index),new{seccion,idUsuario=id});}
  private IActionResult Error(string seccion,int id,string mensaje){if(EsAjax())return BadRequest(new{ok=false,mensaje});TempData["MetasError"]=mensaje;return RedirectToAction(nameof(Index),new{seccion,idUsuario=id>0?(int?)id:null});}
  [HttpGet] public async Task<IActionResult> Index(int? idUsuario,string seccion="H",int pagina=1,int tamano=10){
   if(seccion!="E"&&seccion!="B")seccion="H";if(!new[]{10,25,50,100}.Contains(tamano))tamano=10;
   var vm=new MetasViewModel{IdUsuario=idUsuario,Seccion=seccion,Tamano=tamano,Hoy=Hoy()};
   try{using var c=Conexion();await c.OpenAsync();if(!(await Admin(c,null,seccion=="B"?"RRHH.METAS.VER_BITACORA":seccion=="E"?"RRHH.METAS.EXCEPCIONES":"RRHH.METAS.VER")).HasValue)return StatusCode(403);
    using(var q=Cmd(c,null,"SELECT IdUsuario,Usuario,Estado FROM dbo.T_USUARIO ORDER BY Usuario,IdUsuario"))using(var r=await q.ExecuteReaderAsync())while(await r.ReadAsync())vm.Usuarios.Add(new MetaUsuarioItem{IdUsuario=r.GetInt32(0),Usuario=r.GetString(1),Estado=r.GetBoolean(2)});
    string tabla=seccion=="H"?"dbo.MetasLlamadas":seccion=="E"?"dbo.MetasLlamadasExcepcion":"dbo.MetasLlamadasBitacora";
    string filtro=" FROM "+tabla+" m JOIN dbo.T_USUARIO u ON u.IdUsuario=m.IdUsuario WHERE (@id=0 OR m.IdUsuario=@id)";
    vm.Total=(int)await Scalar(c,null,"SELECT COUNT(*)"+filtro,("@id",idUsuario??0));vm.Pagina=Math.Max(1,Math.Min(pagina,(int)Math.Max(1L,((long)vm.Total+tamano-1)/tamano)));
    string sql=seccion=="H"?@"SELECT m.IdUsuario,u.Usuario,u.Estado,m.MetaLlamadasDia,m.MetaCitadosDia,m.MetaCitadosMes,m.ActivoDia,m.ActivoMes,m.VigenciaDia,m.VigenciaMes,m.VersionFila,
      (SELECT TOP(1) CASE WHEN b.ActivoDia=1 THEN CONCAT(b.MetaLlamadasDia,' / ',b.MetaCitadosDia) ELSE N'Suspendida' END FROM dbo.MetasLlamadasBitacora b WHERE b.IdUsuario=m.IdUsuario AND b.VigenciaDia<=@hoy ORDER BY b.VigenciaDia DESC,b.IdMovimiento DESC),
      (SELECT TOP(1) CASE WHEN b.ActivoMes=1 THEN CONVERT(nvarchar(20),b.MetaCitadosMes) ELSE N'Suspendida' END FROM dbo.MetasLlamadasBitacora b WHERE b.IdUsuario=m.IdUsuario AND b.VigenciaMes<=@hoy ORDER BY b.VigenciaMes DESC,b.IdMovimiento DESC)":seccion=="E"?"SELECT m.IdUsuario,u.Usuario,u.Estado,m.IdExcepcion,m.Tipo,m.FechaInicio,m.FechaFin,m.MetaLlamadasDia,m.MetaCitadosDia,m.MetaCitadosMes,m.Motivo,m.FechaCancelacion,m.VersionFila":"SELECT u.Usuario,m.Accion,m.FechaHora,m.Responsable,m.Motivo,m.Anterior,m.Nuevo";
    string orden=seccion=="H"?"u.Usuario,m.IdUsuario":seccion=="E"?"m.FechaInicio DESC,m.IdExcepcion DESC":"m.IdMovimiento DESC";
    using(var q=Cmd(c,null,sql+filtro+" ORDER BY "+orden+" OFFSET @o ROWS FETCH NEXT @n ROWS ONLY",("@id",idUsuario??0),("@hoy",vm.Hoy),("@o",(vm.Pagina-1)*tamano),("@n",tamano)))using(var r=await q.ExecuteReaderAsync())while(await r.ReadAsync()){
     if(seccion=="H")vm.Filas.Add(new MetaFila{IdUsuario=r.GetInt32(0),Usuario=S(r,1),UsuarioActivo=r.GetBoolean(2),Llamadas=N(r,3),Citados=N(r,4),Mensual=N(r,5),ActivoDia=r.GetBoolean(6),ActivoMes=r.GetBoolean(7),Inicio=r.GetDateTime(8),Fin=r.GetDateTime(9),Version=Convert.ToBase64String((byte[])r[10]),VigenteDia=S(r,11),VigenteMes=S(r,12)});
     else if(seccion=="E")vm.Filas.Add(new MetaFila{IdUsuario=r.GetInt32(0),Usuario=S(r,1),UsuarioActivo=r.GetBoolean(2),IdExcepcion=r.GetInt32(3),Tipo=S(r,4),Inicio=r.GetDateTime(5),Fin=r.GetDateTime(6),Llamadas=N(r,7),Citados=N(r,8),Mensual=N(r,9),Motivo=S(r,10),Cancelacion=r.IsDBNull(11)?(DateTime?)null:r.GetDateTime(11),Version=Convert.ToBase64String((byte[])r[12])});
     else vm.Movimientos.Add(new MetaMovimiento{Usuario=S(r,0),Accion=S(r,1),Fecha=r.GetDateTime(2),Responsable=S(r,3),Motivo=S(r,4),Anterior=S(r,5),Nuevo=S(r,6)});
    }return View("~/Views/RRHH/Reclutamiento/Metas/Index.cshtml",vm);
   }catch(Exception e){log.LogError(e,"Consulta de metas");return StatusCode(500,"No se pudieron consultar las metas. Revisa la instalación.");}
  }
  private static async Task Bitacora(SqlConnection c,SqlTransaction t,int id,int admin,string responsable,string accion,string motivo,string anterior,string nuevo,DateTime? vd=null,DateTime? vm=null,int? l=null,int? d=null,int? m=null,bool? ad=null,bool? am=null,int? ex=null){
   using var q=new SqlCommand(@"INSERT dbo.MetasLlamadasBitacora(IdUsuario,IdResponsable,Responsable,Accion,Motivo,Anterior,Nuevo,VigenciaDia,VigenciaMes,MetaLlamadasDia,MetaCitadosDia,MetaCitadosMes,ActivoDia,ActivoMes,IdExcepcion) VALUES(@id,@admin,@resp,@accion,@mot,@ant,@nuevo,@vd,@vm,@l,@d,@m,@ad,@am,@ex)",c,t);
   void P(string n,SqlDbType tipo,object v){q.Parameters.Add(n,tipo).Value=v??DBNull.Value;}
   P("@id",SqlDbType.Int,id);P("@admin",SqlDbType.Int,admin);P("@resp",SqlDbType.NVarChar,responsable);P("@accion",SqlDbType.VarChar,accion);P("@mot",SqlDbType.NVarChar,motivo);P("@ant",SqlDbType.NVarChar,anterior);P("@nuevo",SqlDbType.NVarChar,nuevo);P("@vd",SqlDbType.Date,vd);P("@vm",SqlDbType.Date,vm);P("@l",SqlDbType.Int,l);P("@d",SqlDbType.Int,d);P("@m",SqlDbType.Int,m);P("@ad",SqlDbType.Bit,ad);P("@am",SqlDbType.Bit,am);P("@ex",SqlDbType.Int,ex);await q.ExecuteNonQueryAsync();
  }
  private static async Task<bool> UsuarioActivo(SqlConnection c,SqlTransaction t,int id)=>await Scalar(c,t,"SELECT IdUsuario FROM dbo.T_USUARIO WHERE IdUsuario=@id AND Estado=1",("@id",id))!=null;
  private static async Task<MetaFila> Bloquear(SqlConnection c,SqlTransaction t,int id){using var q=Cmd(c,t,"SELECT MetaLlamadasDia,MetaCitadosDia,MetaCitadosMes,ActivoDia,ActivoMes,VigenciaDia,VigenciaMes,VersionFila FROM dbo.MetasLlamadas WITH(UPDLOCK,HOLDLOCK) WHERE IdUsuario=@id",("@id",id));using var r=await q.ExecuteReaderAsync();return await r.ReadAsync()?new MetaFila{Llamadas=N(r,0),Citados=N(r,1),Mensual=N(r,2),ActivoDia=r.GetBoolean(3),ActivoMes=r.GetBoolean(4),Inicio=r.GetDateTime(5),Fin=r.GetDateTime(6),Version=Convert.ToBase64String((byte[])r[7])}:null;}
  [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Guardar(MetaGuardarInput x){
   if(!ModelState.IsValid||(x.Tipo!="H"&&x.Tipo!="D"&&x.Tipo!="M")||string.IsNullOrWhiteSpace(x.Motivo))return Error("H",x.IdUsuario,"Revisa los campos y el motivo.");var hoy=Hoy();var mes=Mes(hoy);DateTime f=hoy;
   if(x.Tipo!="H"&&(!Fecha(x.Inicio,out f)||f<(x.Tipo=="D"?hoy:mes)||(x.Tipo=="M"&&f.Day!=1)))return Error("H",x.IdUsuario,"Vigencia inválida; no se admiten cambios retroactivos de periodos cerrados.");
   if((x.Tipo=="H"||x.Tipo=="D")&&(!x.Llamadas.HasValue||!x.Citados.HasValue)||(x.Tipo=="H"||x.Tipo=="M")&&!x.Mensual.HasValue)return Error("H",x.IdUsuario,"Completa los objetivos.");
   try{using var c=Conexion();await c.OpenAsync();using var t=c.BeginTransaction(IsolationLevel.Serializable);var admin=await Admin(c,t,x.Tipo=="H"?"RRHH.METAS.CREAR":"RRHH.METAS.EDITAR");if(!admin.HasValue)return StatusCode(403);if(!await UsuarioActivo(c,t,x.IdUsuario))return Error("H",x.IdUsuario,"Usuario inactivo o inexistente.");var b=await Bloquear(c,t,x.IdUsuario);
    if(x.Tipo=="H"){
     if(b!=null)return Error("H",x.IdUsuario,"Ya existe configuración. Utiliza Editar.");
     await Exec(c,t,"INSERT dbo.MetasLlamadas(IdUsuario,MetaLlamadasDia,MetaCitadosDia,MetaCitadosMes,ActivoDia,ActivoMes,VigenciaDia,VigenciaMes) VALUES(@id,@l,@d,@m,1,1,@h,@mes)",("@id",x.IdUsuario),("@l",x.Llamadas.Value),("@d",x.Citados.Value),("@m",x.Mensual.Value),("@h",hoy),("@mes",mes));
     await Bitacora(c,t,x.IdUsuario,admin.Value,User.Identity.Name,"Asignación",x.Motivo.Trim(),null,Dia(x.Llamadas,x.Citados,true,hoy)+" | "+Mensual(x.Mensual,true,mes),hoy,mes,x.Llamadas,x.Citados,x.Mensual,true,true);
    }else{
     if(b==null||b.Version!=x.Version)return Error("H",x.IdUsuario,"La configuración cambió. Vuelve a abrirla.");
     bool diaria=x.Tipo=="D";if(x.Activo!=(diaria?b.ActivoDia:b.ActivoMes)&&!(await Admin(c,t,"RRHH.METAS.CAMBIAR_ESTADO")).HasValue)return StatusCode(403);if(f<(diaria?b.Inicio:b.Fin))return Error("H",x.IdUsuario,"Existe una vigencia posterior programada. Edita esa fecha o elige una posterior.");
     if(diaria){if(b.Llamadas==x.Llamadas&&b.Citados==x.Citados&&b.ActivoDia==x.Activo&&b.Inicio==f)return Error("H",x.IdUsuario,"No hay cambios.");
      await Exec(c,t,"UPDATE dbo.MetasLlamadas SET MetaLlamadasDia=@l,MetaCitadosDia=@d,ActivoDia=@a,VigenciaDia=@f WHERE IdUsuario=@id",("@l",x.Llamadas.Value),("@d",x.Citados.Value),("@a",x.Activo),("@f",f),("@id",x.IdUsuario));
      await Bitacora(c,t,x.IdUsuario,admin.Value,User.Identity.Name,"Cambio diario",x.Motivo.Trim(),Dia(b.Llamadas,b.Citados,b.ActivoDia,b.Inicio),Dia(x.Llamadas,x.Citados,x.Activo,f),vd:f,l:x.Llamadas,d:x.Citados,ad:x.Activo);
     }else{if(b.Mensual==x.Mensual&&b.ActivoMes==x.Activo&&b.Fin==f)return Error("H",x.IdUsuario,"No hay cambios.");
      await Exec(c,t,"UPDATE dbo.MetasLlamadas SET MetaCitadosMes=@m,ActivoMes=@a,VigenciaMes=@f WHERE IdUsuario=@id",("@m",x.Mensual.Value),("@a",x.Activo),("@f",f),("@id",x.IdUsuario));
      await Bitacora(c,t,x.IdUsuario,admin.Value,User.Identity.Name,"Cambio mensual",x.Motivo.Trim(),Mensual(b.Mensual,b.ActivoMes,b.Fin),Mensual(x.Mensual,x.Activo,f),vm:f,m:x.Mensual,am:x.Activo);
     }
    }t.Commit();return Volver("H",x.IdUsuario,"Meta guardada y auditada.");
   }catch(Exception e){log.LogError(e,"Guardar metas");return Error("H",x.IdUsuario,"No se pudo guardar. Ningún cambio parcial fue confirmado.");}
  }
  [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Excepcion(MetaGuardarInput x){
   var hoy=Hoy();if(!ModelState.IsValid||string.IsNullOrWhiteSpace(x.Motivo)||!Fecha(x.Inicio,out var f)||(x.Tipo!="D"&&x.Tipo!="M"))return Error("E",x.IdUsuario,"Revisa los campos de la excepción.");
   DateTime fin;if(x.Tipo=="D"){if(f<hoy||!Fecha(x.Fin,out fin)||fin<f||!x.Llamadas.HasValue||!x.Citados.HasValue)return Error("E",x.IdUsuario,"Rango diario o metas inválidos.");}else{if(f<Mes(hoy)||f.Day!=1||!x.Mensual.HasValue)return Error("E",x.IdUsuario,"Mes u objetivo inválido.");fin=f.AddMonths(1).AddDays(-1);}
   try{using var c=Conexion();await c.OpenAsync();using var t=c.BeginTransaction(IsolationLevel.Serializable);var admin=await Admin(c,t,"RRHH.METAS.EXCEPCIONES");if(!admin.HasValue)return StatusCode(403);if(!await UsuarioActivo(c,t,x.IdUsuario)||await Bloquear(c,t,x.IdUsuario)==null)return Error("E",x.IdUsuario,"Asigna primero una meta habitual a un usuario activo.");
    var existe=await Scalar(c,t,"SELECT TOP(1) IdExcepcion FROM dbo.MetasLlamadasExcepcion WHERE IdUsuario=@id AND Tipo=@tipo AND FechaInicio<=@fin AND FechaFin>=@f AND (FechaCancelacion IS NULL OR (FechaCancelacion>@f AND FechaCancelacion>FechaInicio))",("@id",x.IdUsuario),("@tipo",x.Tipo),("@fin",fin),("@f",f));if(existe!=null)return Error("E",x.IdUsuario,"Ya existe una excepción superpuesta.");
    // Valores nulos tipados para SQL; los parámetros omitidos del otro tipo no se guardan.
    string sql=x.Tipo=="D"?"INSERT dbo.MetasLlamadasExcepcion(IdUsuario,Tipo,FechaInicio,FechaFin,MetaLlamadasDia,MetaCitadosDia,Motivo) OUTPUT INSERTED.IdExcepcion VALUES(@id,'D',@f,@fin,@l,@d,@mot)":"INSERT dbo.MetasLlamadasExcepcion(IdUsuario,Tipo,FechaInicio,FechaFin,MetaCitadosMes,Motivo) OUTPUT INSERTED.IdExcepcion VALUES(@id,'M',@f,@fin,@m,@mot)";
    int ex=(int)await Scalar(c,t,sql,("@id",x.IdUsuario),("@f",f),("@fin",fin),("@l",x.Llamadas),("@d",x.Citados),("@m",x.Mensual),("@mot",x.Motivo.Trim()));
    string detalle=(x.Tipo=="D"?$"Llamadas: {x.Llamadas}; Citados: {x.Citados}":$"Citados mensuales: {x.Mensual}")+$"; {f:dd/MM/yyyy} – {fin:dd/MM/yyyy}";
    await Bitacora(c,t,x.IdUsuario,admin.Value,User.Identity.Name,"Excepción",x.Motivo.Trim(),null,detalle,ex:ex);t.Commit();return Volver("E",x.IdUsuario,"Excepción registrada.");
   }catch(Exception e){log.LogError(e,"Guardar excepción");return Error("E",x.IdUsuario,"No se pudo registrar la excepción.");}
  }
  [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Cancelar(int idUsuario,int idExcepcion,string version,string motivo){
   if(string.IsNullOrWhiteSpace(motivo)||motivo.Length>500)return Error("E",idUsuario,"Indica el motivo de cancelación.");
   try{using var c=Conexion();await c.OpenAsync();using var t=c.BeginTransaction(IsolationLevel.Serializable);var admin=await Admin(c,t,"RRHH.METAS.EXCEPCIONES");if(!admin.HasValue)return StatusCode(403);if(await Bloquear(c,t,idUsuario)==null)return Error("E",idUsuario,"Configuración inexistente.");
    string tipo;DateTime inicio,fin;string detalle;using(var q=Cmd(c,t,"SELECT Tipo,FechaInicio,FechaFin,FechaCancelacion,VersionFila,MetaLlamadasDia,MetaCitadosDia,MetaCitadosMes FROM dbo.MetasLlamadasExcepcion WHERE IdExcepcion=@ex AND IdUsuario=@id",("@ex",idExcepcion),("@id",idUsuario)))using(var r=await q.ExecuteReaderAsync()){
     if(!await r.ReadAsync()||!r.IsDBNull(3)||!Version(version,(byte[])r[4]))return Error("E",idUsuario,"Excepción modificada o no disponible.");tipo=S(r,0);inicio=r.GetDateTime(1);fin=r.GetDateTime(2);detalle=tipo=="D"?$"Llamadas: {N(r,5)}; Citados: {N(r,6)}":$"Citados mensuales: {N(r,7)}";}
    var hoy=Hoy();if(fin<hoy)return Error("E",idUsuario,"No se cancela un periodo cerrado.");var f=tipo=="M"?Mes(hoy):hoy;
    await Exec(c,t,"UPDATE dbo.MetasLlamadasExcepcion SET FechaCancelacion=@f WHERE IdExcepcion=@ex",("@f",f),("@ex",idExcepcion));await Bitacora(c,t,idUsuario,admin.Value,User.Identity.Name,"Cancelar excepción",motivo.Trim(),detalle+$"; {inicio:dd/MM/yyyy} – {fin:dd/MM/yyyy}",$"Cancelada desde {f:dd/MM/yyyy}",ex:idExcepcion);t.Commit();return Volver("E",idUsuario,"Excepción cancelada; historial conservado.");
   }catch(Exception e){log.LogError(e,"Cancelar excepción");return Error("E",idUsuario,"No se pudo cancelar la excepción.");}
  }
 }
}
