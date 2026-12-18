using System;
using System.Collections.Generic;
namespace SistGurkas.Models.Configuracion;
public sealed class SeguridadViewModel
{
    // V11: filtros y total de auditoría; las otras secciones conservan el contrato V10.
    public long AuditoriaTotal { get; set; }
    public string AuditoriaUsuario { get; set; } = "";
    public string AuditoriaResponsable { get; set; } = "";
    public string AuditoriaIP { get; set; } = "";
    public string AuditoriaDesde { get; set; } = "";
    public string AuditoriaHasta { get; set; } = "";
    public string AuditoriaAviso { get; set; } = "";
    public string Seccion { get; set; } = "";
    public string Filtro { get; set; } = "";
    public string Estado { get; set; } = "";
    public int Pagina { get; set; } = 1;
    public int Tamano { get; set; } = 10;
    public int Total { get; set; }
    public int Id { get; set; }
    public int ActorId { get; set; }
    public string Firma { get; set; } = "";
    public string Detalle { get; set; } = "";
    public HashSet<int> Protegidos { get; set; } = new();
    public bool Escritura { get; set; }
    public bool Claves { get; set; }
    // V12: disponibilidad del alta independiente del restablecimiento pendiente.
    public bool AltaDisponible { get; set; }
    public string AltaAviso { get; set; } = "";
    public List<Dictionary<string,object?>> RolesCreacion { get; set; } = new();
    public List<Dictionary<string,object?>> Filas { get; set; } = new();
    public List<Dictionary<string,object?>> Opciones { get; set; } = new();
    public HashSet<string> Permisos { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
// Implementar con EXACTAMENTE el mismo algoritmo, formato y parámetros del Login vigente.
public interface IHashClaveConfiguracion
{
    string Generar(string clave);
}
