namespace PortalTarefas.Web.Dtos;

public class TarefaDetalheDto
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public bool Concluida { get; set; }
    public DateTime Prazo { get; set; }
    public string RowVersion { get; set; } = string.Empty;
}