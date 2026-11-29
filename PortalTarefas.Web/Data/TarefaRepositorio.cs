
using PortalTarefas.Web.Models;

namespace PortalTarefas.Web.Data;

public static class TarefaRepositorio
{
    public static List<Tarefa> Tarefas { get; } = new()
    {
        new Tarefa
        {
            Id = 1,
            Titulo = "Desenvolver tela de login",
            Concluida = false,
            Prazo = DateTime.Today.AddDays(5)
        },
        new Tarefa
        {
            Id = 2,
            Titulo = "Implementar cadastro de usuários",
            Concluida = true,
            Prazo = DateTime.Today.AddDays(2)
        },
        new Tarefa
        {
            Id = 3,
            Titulo = "Criar painel de tarefas",
            Concluida = false,
            Prazo = DateTime.Today.AddDays(10)
        }
    };
}
