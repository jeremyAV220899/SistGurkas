using System.ComponentModel.DataAnnotations;
namespace SistGurkas.Models.Acceso;
public sealed class BootstrapAdminViewModel
{
    [Required(ErrorMessage = "Ingresa los nombres.")][StringLength(150)] public string Nombres { get; set; } = "";
    [Required(ErrorMessage = "Ingresa los apellidos.")][StringLength(150)] public string Apellidos { get; set; } = "";
    [Required(ErrorMessage = "Ingresa un usuario.")][StringLength(80, MinimumLength = 3)][RegularExpression(@"^[a-zA-Z0-9._-]+$", ErrorMessage = "Usa letras, números, punto, guion o guion bajo.")] public string Usuario { get; set; } = "";
    [Required(ErrorMessage = "Ingresa un correo.")][EmailAddress][StringLength(180)] public string Correo { get; set; } = "";
    [Required(ErrorMessage = "Ingresa una contraseña.")][StringLength(100, MinimumLength = 12, ErrorMessage = "La contraseña debe tener al menos 12 caracteres.")][RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).{12,}$", ErrorMessage = "Debe incluir mayúscula, minúscula, número y símbolo.")] public string Clave { get; set; } = "";
    [Required(ErrorMessage = "Confirma la contraseña.")][Compare(nameof(Clave), ErrorMessage = "Las contraseñas no coinciden.")] public string ConfirmarClave { get; set; } = "";
}
