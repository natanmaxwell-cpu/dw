using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using PortalTarefas.Web.Data;
using PortalTarefas.Web.Filters;
using PortalTarefas.Web.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<LogAcaoFilter>();
});

builder.Services.AddOpenApi();

builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics =>
    {
        metrics
            .AddMeter("PortalTarefas.Metricas")
            .AddConsoleExporter();
    })
    .WithTracing(tracing =>
    {
        tracing
            .SetSampler(new AlwaysOnSampler())
            .AddSource("PortalTarefas.Tracing")
            .AddConsoleExporter();
    });

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;

    options.AddFixedWindowLimiter("LimiteRequisicoes", limiterOptions =>
    {
        limiterOptions.PermitLimit = 5;
        limiterOptions.Window = TimeSpan.FromSeconds(10);
        limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiterOptions.QueueLimit = 0;
    });
});

builder.Services.AddOutputCache(options =>
{
    options.AddPolicy("CachePublico", policy =>
    {
        policy.Expire(TimeSpan.FromSeconds(30));
    });
});

builder.Services.AddHealthChecks()
    .AddCheck(
        "aplicacao",
        () => HealthCheckResult.Healthy("Aplicação em execução."),
        tags: new[] { "live" })
    .AddDbContextCheck<AppDbContext>(
        "banco de dados",
        tags: new[] { "ready" });

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services
    .AddIdentityApiEndpoints<IdentityUser>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredLength = 8;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("EditarOutraEquipe", policy =>
        policy.RequireClaim("Permissao", "EditarOutraEquipe"));
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("PortalPolicy", policy =>
    {
        policy.WithOrigins(
                "http://localhost:5500",
                "http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

var contadorRequisicoes = new Meter(
    "PortalTarefas.Metricas",
    "1.0.0")
    .CreateCounter<long>("portal.requisicoes.total");

var activitySource = new ActivitySource("PortalTarefas.Tracing");

app.Use(async (context, next) =>
{
    contadorRequisicoes.Add(1);
    await next();
});

app.Use(async (context, next) =>
{
    using var activity = activitySource.StartActivity(
        $"{context.Request.Method} {context.Request.Path}");

    activity?.SetTag("http.request.method", context.Request.Method);
    activity?.SetTag("url.path", context.Request.Path.Value);

    await next();

    activity?.SetTag(
        "http.response.status_code",
        context.Response.StatusCode);
});

app.UseExceptionHandler("/Home/Erro");
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseCors("PortalPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();

app.MapOpenApi();
app.MapControllers();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapIdentityApi<IdentityUser>();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    db.Database.Migrate();

    if (!db.Tarefas.Any())
    {
        db.Tarefas.AddRange(
            new Tarefa
            {
                Titulo = "Desenvolver tela de login",
                Concluida = false,
                Prazo = DateTime.Today.AddDays(5)
            },
            new Tarefa
            {
                Titulo = "Implementar cadastro de usuários",
                Concluida = true,
                Prazo = DateTime.Today.AddDays(2)
            },
            new Tarefa
            {
                Titulo = "Criar painel de tarefas",
                Concluida = false,
                Prazo = DateTime.Today.AddDays(10)
            }
        );

        db.SaveChanges();
    }

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

    foreach (var role in new[] { "Usuario", "Administrador" })
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }

    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

    var usuarioTeste = await userManager.FindByEmailAsync("teste@portaltarefas.local");

    if (usuarioTeste != null &&
        !await userManager.IsInRoleAsync(usuarioTeste, "Usuario"))
    {
        await userManager.AddToRoleAsync(usuarioTeste, "Usuario");
    }
}

var falhasConsecutivas = 0;
DateTimeOffset? circuitoAbertoAte = null;
var sincronizacaoCircuito = new object();

app.MapGet("/api/status", () => Results.Ok(new
{
    mensagem = "API Portal de Tarefas funcionando"
}))
.RequireRateLimiting("LimiteRequisicoes");

app.MapGet("/api/cache", () => Results.Ok(new
{
    mensagem = "Resposta armazenada em cache.",
    horario = DateTime.Now
}))
.CacheOutput("CachePublico");

app.MapGet("/api/resiliencia/retry", async () =>
{
    for (var tentativa = 1; tentativa <= 3; tentativa++)
    {
        try
        {
            if (tentativa < 3)
            {
                throw new HttpRequestException(
                    "Falha temporária simulada.");
            }

            return Results.Ok(new
            {
                mensagem = "Operação concluída após novas tentativas.",
                tentativas = tentativa
            });
        }
        catch (HttpRequestException) when (tentativa < 3)
        {
            await Task.Delay(300);
        }
    }

    return Results.StatusCode(503);
});

app.MapGet("/api/resiliencia/circuit-breaker", (bool falhar = true) =>
{
    lock (sincronizacaoCircuito)
    {
        var agora = DateTimeOffset.UtcNow;

        if (circuitoAbertoAte.HasValue &&
            agora < circuitoAbertoAte.Value)
        {
            return Results.Json(new
            {
                mensagem = "Circuit Breaker aberto. Requisição bloqueada.",
                disponivelNovamenteEm = circuitoAbertoAte.Value
            }, statusCode: 503);
        }

        if (circuitoAbertoAte.HasValue &&
            agora >= circuitoAbertoAte.Value)
        {
            circuitoAbertoAte = null;
            falhasConsecutivas = 0;
        }

        if (!falhar)
        {
            falhasConsecutivas = 0;
            circuitoAbertoAte = null;

            return Results.Ok(new
            {
                mensagem = "Dependência recuperada. Circuito fechado."
            });
        }

        falhasConsecutivas++;

        if (falhasConsecutivas >= 3)
        {
            circuitoAbertoAte = agora.AddSeconds(15);

            return Results.Json(new
            {
                mensagem = "Limite de falhas atingido. Circuit Breaker aberto.",
                falhas = falhasConsecutivas,
                bloqueioSegundos = 15
            }, statusCode: 503);
        }

        return Results.Json(new
        {
            mensagem = "Falha simulada na dependência.",
            falhas = falhasConsecutivas,
            limite = 3
        }, statusCode: 503);
    }
});

app.MapGet("/tarefas/{id:int}", (int id) =>
    Results.Ok(new
    {
        id,
        descricao = "Tarefa consultada",
        concluida = false
    }));

app.MapGet("/tarefas", (bool? concluida) =>
    Results.Ok(new { filtro = concluida }));

app.MapGet("/origem", (HttpRequest request) =>
    Results.Ok(new
    {
        origem = request.Headers["X-Origem"].ToString()
    }));

app.MapPost("/tarefas", (int id, string descricao, bool concluida) =>
    Results.Ok(new { id, descricao, concluida }));

app.MapGet("/erro", (HttpContext context) =>
{
    throw new Exception("Erro de teste");
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapGet("/api/tarefas/ef", async (AppDbContext db) =>
{
    var tarefas = await db.Tarefas
        .AsNoTracking()
        .Select(t => new
        {
            t.Id,
            t.Titulo,
            t.Concluida
        })
        .ToListAsync();

    return Results.Ok(tarefas);
});

app.MapGet("/api/tarefas/ado", async (IConfiguration configuration) =>
{
    var connectionString =
        configuration.GetConnectionString("DefaultConnection");

    var tarefas = new List<object>();

    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();

    await using var command = new SqlCommand(
        "SELECT Id, Titulo, Concluida FROM Tarefas",
        connection);

    await using var reader = await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        tarefas.Add(new
        {
            Id = reader.GetInt32(0),
            Titulo = reader.GetString(1),
            Concluida = reader.GetBoolean(2)
        });
    }

    return Results.Ok(tarefas);
});

app.MapPost("/api/transacoes/sucesso", async (AppDbContext db) =>
{
    await using var transaction = await db.Database.BeginTransactionAsync();

    try
    {
        db.Tarefas.Add(new Tarefa
        {
            Titulo = "Teste de transação confirmada",
            Concluida = false,
            Prazo = DateTime.Today.AddDays(1)
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Results.Ok("Transação confirmada. Registro salvo no banco.");
    }
    catch
    {
        await transaction.RollbackAsync();
        return Results.Problem("Erro na transação.");
    }
});

app.MapPost("/api/transacoes/rollback", async (AppDbContext db) =>
{
    await using var transaction = await db.Database.BeginTransactionAsync();

    try
    {
        db.Tarefas.Add(new Tarefa
        {
            Titulo = "Teste de rollback",
            Concluida = false,
            Prazo = DateTime.Today.AddDays(1)
        });

        await db.SaveChangesAsync();
        await transaction.RollbackAsync();

        return Results.Ok("Rollback executado. Registro não foi mantido.");
    }
    catch
    {
        await transaction.RollbackAsync();
        return Results.Problem("Erro ao executar rollback.");
    }
});

app.MapPost("/api/concorrencia/{id:int}", async (
    int id,
    IServiceScopeFactory scopeFactory) =>
{
    await using var scope1 = scopeFactory.CreateAsyncScope();
    await using var scope2 = scopeFactory.CreateAsyncScope();

    var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
    var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();

    var tarefa1 = await db1.Tarefas.FirstOrDefaultAsync(t => t.Id == id);
    var tarefa2 = await db2.Tarefas.FirstOrDefaultAsync(t => t.Id == id);

    if (tarefa1 == null || tarefa2 == null)
        return Results.NotFound("Tarefa não encontrada.");

    tarefa1.Titulo += " - edição A";
    tarefa2.Titulo += " - edição B";

    await db1.SaveChangesAsync();

    try
    {
        await db2.SaveChangesAsync();

        return Results.Ok("As duas alterações foram salvas.");
    }
    catch (DbUpdateConcurrencyException)
    {
        return Results.Conflict(
            "Conflito de concorrência: a tarefa foi alterada por outra operação.");
    }
});

app.MapGet("/api/seguranca/privado", (HttpContext context) =>
    Results.Ok(new
    {
        mensagem = "Acesso autenticado autorizado.",
        usuario = context.User.Identity?.Name
    }))
    .RequireAuthorization();

app.MapGet("/api/seguranca/administracao", () =>
    Results.Ok(new
    {
        mensagem = "Acesso de administrador autorizado."
    }))
    .RequireAuthorization(policy =>
        policy.RequireRole("Administrador"));

app.MapGet("/api/seguranca/outra-equipe", () =>
    Results.Ok(new
    {
        mensagem = "Permissão para editar outra equipe concedida."
    }))
    .RequireAuthorization("EditarOutraEquipe");

app.Run();
