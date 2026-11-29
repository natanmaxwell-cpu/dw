using System.ComponentModel.DataAnnotations;

namespace PortalTarefas.Web.Dtos;

public class AtualizarTarefaDto : IValidatableObject
{
    [Required(ErrorMessage = "O título é obrigatório.")]
    [StringLength(100, ErrorMessage = "O título deve ter no máximo 100 caracteres.")]
    public string Titulo { get; set; } = string.Empty;

    public bool Concluida { get; set; }

    [Required(ErrorMessage = "O prazo é obrigatório.")]
    public DateTime Prazo { get; set; }

    [Required(ErrorMessage = "A versão do registro é obrigatória.")]
    public string RowVersion { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (Prazo.Date < DateTime.Today)
        {
            yield return new ValidationResult(
                "O prazo não pode estar no passado.",
                new[] { nameof(Prazo) });
        }

        bool versaoInvalida = false;

        try
        {
            Convert.FromBase64String(RowVersion);
        }
        catch (FormatException)
        {
            versaoInvalida = true;
        }

        if (versaoInvalida)
        {
            yield return new ValidationResult(
                "A versão do registro é inválida.",
                new[] { nameof(RowVersion) });
        }
    }
}
