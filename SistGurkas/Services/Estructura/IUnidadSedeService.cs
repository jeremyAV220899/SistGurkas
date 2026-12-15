using SistGurkas.Models.Estructura;
namespace SistGurkas.Services.Estructura;
public interface IUnidadSedeService
{
    Task<List<UnidadVm>> Unidades();
    Task<List<SedeVm>> Sedes(string? codigoUnidad);
    Task<List<UnidadOpcionVm>> UnidadesOpcion();
    Task<int> CrearUnidad(UnidadCrearVm q);
    Task EditarUnidad(UnidadEditarVm q);
    Task<int> CrearSede(SedeCrearVm q);
    Task EditarSede(SedeEditarVm q);
    Task<List<UbicacionGeoVm>> Ubicaciones(string tipo, int id);
    Task<long> CrearUbicacion(UbicacionGeoCrearVm q);
    Task CambiarEstadoUbicacion(UbicacionGeoEstadoVm q);
}
