using System.ComponentModel.DataAnnotations;

namespace PortalTarefas.Web.Dtos;

public class CriarTarefaDto : IValidatableObject
{
    [Required(ErrorMessage = "O título é obrigatório.")]
    [StringLength(100, ErrorMessage = "O título deve ter no máximo 100 caracteres.")]
    public string Titulo { get; set; } = string.Empty;

    public bool Concluida { get; set; }

    [Required(ErrorMessage = "O prazo é obrigatório.")]
    public DateTime Prazo { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (Prazo.Date < DateTime.Today)
        {
            yield return new ValidationResult(
                "O prazo não pode estar no passado.",
                new[] { nameof(Prazo) });
        }
    }
}