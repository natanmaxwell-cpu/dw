namespace PortalTarefas.Web.Dtos;

public class TarefaResumoDto
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public bool Concluida { get; set; }
    public DateTime Prazo { get; set; }
}