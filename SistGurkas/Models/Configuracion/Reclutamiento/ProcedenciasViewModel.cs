using System.Collections.Generic;
namespace SistGurkas.Models.Configuracion.Reclutamiento;
public class ProcedenciaCatalogo
{
    public int IdProcedencia { get; set; }
    public string NombreProcedencia { get; set; } = "";
    public bool Activo { get; set; }
}
public class ProcedenciasViewModel
{
    public List<ProcedenciaCatalogo> Procedencias { get; set; } = new();
}
