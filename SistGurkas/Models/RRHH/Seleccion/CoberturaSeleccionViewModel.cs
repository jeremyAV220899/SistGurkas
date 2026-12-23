using System;
using System.Collections.Generic;
using SistGurkas.Models.Operaciones.RequerimientoPersonal;
namespace SistGurkas.Models.RRHH.Seleccion;
public sealed class CoberturaSeleccionViewModel
{
    public string Buscar { get; set; } = "";
    public string Cobertura { get; set; } = "";
    public int Pagina { get; set; } = 1;
    public long Total { get; set; }
    public long Completados { get; set; }
    public long Solicitados { get; set; }
    public long Cubiertos { get; set; }
    public long Faltantes => Solicitados - Cubiertos;
    public long Paginas => Total == 0 ? 1 : (Total + 24) / 25;
    public List<CoberturaSeleccionFila> Filas { get; } = new();
}
public sealed class CoberturaSeleccionFila
{
    public long Id { get; set; }
    public string Codigo { get; set; } = "";
    public DateTime FechaEnvio { get; set; }
    public DateTime FechaRequerida { get; set; }
    public string Prioridad { get; set; } = "";
    public long Solicitados { get; set; }
    public long Cubiertos { get; set; }
    public long Faltantes => Solicitados - Cubiertos;
    public decimal Porcentaje => Solicitados == 0 ? 0 : 100m * Cubiertos / Solicitados;
    public RequerimientoRegistro Ficha { get; set; } = new();
}
