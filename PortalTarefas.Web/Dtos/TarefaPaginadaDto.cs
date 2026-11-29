namespace PortalTarefas.Web.Dtos;

public class TarefaPaginadaDto
{
    public int Pagina { get; set; }
    public int Tamanho { get; set; }
    public int TotalRegistros { get; set; }
    public int TotalPaginas { get; set; }
    public IEnumerable<TarefaResumoDto> Dados { get; set; } =
        Enumerable.Empty<TarefaResumoDto>();
}
