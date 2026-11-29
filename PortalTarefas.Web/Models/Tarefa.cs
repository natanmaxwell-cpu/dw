using System.ComponentModel.DataAnnotations;

namespace PortalTarefas.Web.Models;

public class Tarefa : IValidatableObject
{
    public int Id { get; set; }
	
	[Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();


    [Required(ErrorMessage = "O título é obrigatório.")]
    [StringLength(100, ErrorMessage = "O título deve ter no máximo 100 caracteres.")]
    [Display(Name = "Título")]
    public string Titulo { get; set; } = string.Empty;

    [Display(Name = "Concluída")]
    public bool Concluida { get; set; }

    [Required(ErrorMessage = "O prazo é obrigatório.")]
    [DataType(DataType.Date)]
    [Display(Name = "Prazo")]
    public DateTime Prazo { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (Prazo.Date < DateTime.Today)
        {
            yield return new ValidationResult(
                "O prazo não pode estar no passado.",
                new[] { nameof(Prazo) }
            );
        }
    }
}
