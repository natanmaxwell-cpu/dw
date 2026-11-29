using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

namespace PortalTarefas.Web.Filters;

public class LogAcaoFilter : IActionFilter
{
    private readonly ILogger<LogAcaoFilter> _logger;

    public LogAcaoFilter(ILogger<LogAcaoFilter> logger)
    {
        _logger = logger;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        _logger.LogInformation(
            "Executando ação {Action} | Requisição {TraceId}",
            context.ActionDescriptor.DisplayName,
            context.HttpContext.TraceIdentifier
        );
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
        _logger.LogInformation(
            "Ação finalizada {Action} | Status {StatusCode} | Requisição {TraceId}",
            context.ActionDescriptor.DisplayName,
            context.HttpContext.Response.StatusCode,
            context.HttpContext.TraceIdentifier
        );
    }
}