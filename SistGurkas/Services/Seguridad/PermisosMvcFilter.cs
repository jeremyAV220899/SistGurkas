using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;

namespace SistGurkas.Services.Seguridad;

// Integración inicial: lista explícita de acciones revisadas. Las demás son solo ADMIN_ERP
// hasta revisar sus controladores. No sustituye validaciones de negocio/propiedad de registros.
public sealed class PermisosMvcFilter : IAsyncAuthorizationFilter
{
    private readonly IConfiguration config;
    private readonly ILogger<PermisosMvcFilter> logger;
    public PermisosMvcFilter(IConfiguration config, ILogger<PermisosMvcFilter> logger)
    { this.config = config; this.logger = logger; }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor action) return;
        var controlador = action.ControllerName;
        var nombre = action.ActionName;
        // Conserva bootstrap, login y logout existentes, incluidos sus atributos.
        if (controlador == "Acceso" && (nombre == "Index" || nombre == "Bootstrap" || nombre == "Logout")) return;
        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        { context.Result = new ChallengeResult(); return; }
        var acceso = await PermisosService.LeerAccesoAsync(context.HttpContext, config, logger);
        if (acceso.ErrorConsulta) { context.Result = new StatusCodeResult(503); return; }
        if (!acceso.UsuarioValido) { context.Result = new StatusCodeResult(403); return; }
        if (acceso.EsAdministrador) return;
        bool Tiene(string p) => acceso.Tiene(p);
        bool Llamadas(string p) => Tiene("RRHH.LLAMADAS.VER") && Tiene("RRHH.LLAMADAS." + p);
        bool Personal(string p) => Tiene("RRHH.LISTANEGRA.VER") && Tiene("RRHH.LISTANEGRA." + p);
        bool Operaciones(string p) => Tiene("OPERACIONES.REQUERIMIENTOS.VER") && Tiene("OPERACIONES.REQUERIMIENTOS." + p);
        bool permitido = controlador switch
        {
            "Home" => nombre is "Index" or "Error",
            "Acceso" => nombre is "EstadoSesion" or "ActividadSesion",
            "Reclutamiento" => nombre switch
            {
                "Index" => Llamadas("VER"),
                "CatalogoEmpresasEntrevista" or "BuscarDistritos" or "CatalogoLaboral" or "CatalogoProcedencias" => Llamadas("REGISTRAR") || Llamadas("REINTENTAR"),
                "ConsultarCelular" => Llamadas("VER_BITACORA"),
                "ConsultarListaNegra" => Llamadas("CONSULTAR_LISTANEGRA"),
                "RegistrarObservacionListaNegra" => Llamadas("CONSULTAR_LISTANEGRA") && Llamadas("REGISTRAR") && Llamadas("REINTENTAR"),
                "Registrar" => Llamadas("REGISTRAR"),
                "NuevoIntento" => Llamadas("REINTENTAR"),
                _ => false
            },
            // Metas V6 valida además las operaciones concretas dentro de su controlador.
            "Metas" => Tiene("RRHH.METAS.VER") && (nombre is "Index" or "Guardar" or "Excepcion" or "Cancelar"),
            "ListaNegra" => nombre switch
            {
                "Index" or "Datos" => Personal("VER"),
                // Guardar combina alta/edición y deja incidencias pendientes de revisión.
                "Guardar" => Personal("CREAR") && Personal("EDITAR") && Personal("CAMBIAR_ESTADO"),
                "Estado" => Personal("CAMBIAR_ESTADO"),
                _ => false
            },
            "RequerimientoPersonal" => nombre switch
            {
                "Index" or "Datos" => Operaciones("VER"),
                "Bitacora" => Operaciones("VER_BITACORA"),
                // Guardar admite alta, modificación y envío; exigir los tres en esta fase.
                "Guardar" => Operaciones("CREAR") && Operaciones("EDITAR") && Operaciones("ENVIAR"),
                "Cancelar" => Operaciones("CANCELAR"),
                _ => false
            },
            "Postulantes" => Tiene(PermisosService.PostulantesSeleccion) && nombre == "Index",
            "CoberturaSeleccion" => Tiene("RRHH.SELECCION.REQUERIMIENTOS.VER") && nombre == "Index",
            "NotificacionesSeleccion" => Tiene(PermisosService.NotificacionesSeleccion) && (nombre is "Estado" or "Listar" or "Leer"),
            _ => false
        };
        if (!permitido) context.Result = new StatusCodeResult(403);
    }
}
