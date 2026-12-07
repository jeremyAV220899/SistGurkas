using System.ComponentModel.DataAnnotations;
namespace SistGurkas.Models.Acceso;
public class LoginViewModel
{
 [Required(ErrorMessage="Ingresa tu usuario.")] public string Usuario {get;set;}="";
 [Required(ErrorMessage="Ingresa tu contraseña.")] public string Clave {get;set;}="";
}
