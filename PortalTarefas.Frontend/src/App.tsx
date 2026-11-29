import { createContext, useContext, useEffect, useState } from "react";
import {
  BrowserRouter,
  Routes,
  Route,
  Link,
  Navigate,
  useNavigate,
  useLocation,
  useParams,
  useSearchParams
} from "react-router-dom";
import {
  ApiError,
  entrar,
  listarTarefas,
  buscarTarefa,
  obterToken,
  removerToken
} from "./services/api";
import type {
  Tarefa,
  TarefaDetalhe
} from "./services/api";
import "./App.css";

interface AuthContextType {
  autenticado: boolean;
  sair: () => void;
}

const AuthContext = createContext<AuthContextType | null>(null);

function useAuth() {
  const context = useContext(AuthContext);

  if (!context) {
    throw new Error("Contexto de autenticação não disponível.");
  }

  return context;
}

function formatarData(data: string) {
  if (!data) return "Não informada";

  const [ano, mes, dia] = data.slice(0, 10).split("-");
  return `${dia}/${mes}/${ano}`;
}

function ProtecaoRota({ children }: { children: React.ReactNode }) {
  const { autenticado } = useAuth();
  const location = useLocation();

  if (!autenticado) {
    return <Navigate to="/login" replace state={{ from: location }} />;
  }

  return <>{children}</>;
}

function BotaoSair() {
  const { sair } = useAuth();
  const navigate = useNavigate();

  function encerrarSessao() {
    sair();
    navigate("/login", { replace: true });
  }

  return (
    <button onClick={encerrarSessao}>
      Sair
    </button>
  );
}

function Login() {
  const { autenticado } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const [email, setEmail] = useState("");
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState("");
  const [carregando, setCarregando] = useState(false);

  const destino = location.state?.from?.pathname || "/";

  useEffect(() => {
    if (autenticado) {
      navigate("/", { replace: true });
    }
  }, [autenticado, navigate]);

  async function realizarLogin(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErro("");
    setCarregando(true);

    try {
      await entrar(email, senha);
      window.location.replace(destino);
    } catch (error) {
      setErro(
        error instanceof Error
          ? error.message
          : "Não foi possível realizar o login."
      );
    } finally {
      setCarregando(false);
    }
  }

  return (
    <main className="container">
      <section className="painel">
        <h1>Portal de Tarefas</h1>
        <h2>Entrar no sistema</h2>

        <form onSubmit={realizarLogin}>
          <div>
            <label htmlFor="email">E-mail</label>
            <input
              id="email"
              type="email"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              required
            />
          </div>

          <div>
            <label htmlFor="senha">Senha</label>
            <input
              id="senha"
              type="password"
              value={senha}
              onChange={(event) => setSenha(event.target.value)}
              required
            />
          </div>

          {erro && (
            <div className="erro">
              <p>{erro}</p>
            </div>
          )}

          <button type="submit" disabled={carregando}>
            {carregando ? "Entrando..." : "Entrar"}
          </button>
        </form>
      </section>
    </main>
  );
}

function ListaTarefas() {
  const [tarefas, setTarefas] = useState<Tarefa[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState("");
  const [total, setTotal] = useState(0);
  const [totalPaginas, setTotalPaginas] = useState(1);
  const [params, setParams] = useSearchParams();

  const pagina = Math.max(1, Number(params.get("pagina")) || 1);

  useEffect(() => {
    const controller = new AbortController();

    async function carregar() {
      setCarregando(true);
      setErro("");

      try {
        const resultado = await listarTarefas(
          pagina,
          5,
          controller.signal
        );

        setTarefas(resultado.dados);
        setTotal(resultado.totalRegistros);
        setTotalPaginas(resultado.totalPaginas);
      } catch (error) {
        if (error instanceof Error && error.name === "AbortError") return;

        setErro(
          error instanceof Error
            ? error.message
            : "Não foi possível carregar as tarefas."
        );
      } finally {
        if (!controller.signal.aborted) {
          setCarregando(false);
        }
      }
    }

    carregar();

    return () => controller.abort();
  }, [pagina]);

  function mudarPagina(novaPagina: number) {
    setParams({ pagina: String(novaPagina) });
  }

  return (
    <main className="container">
      <header className="topo">
        <div>
          <h1>Portal de Tarefas</h1>
          <p>Gerenciamento de tarefas</p>
        </div>

        <div>
          <span className="contador">{total} tarefas</span>
          <BotaoSair />
        </div>
      </header>

      <section className="painel">
        <h2>Lista de tarefas</h2>

        {carregando && <p className="mensagem">Carregando tarefas...</p>}

        {!carregando && erro && (
          <div className="erro">
            <strong>Não foi possível carregar os dados.</strong>
            <p>{erro}</p>
            <button onClick={() => mudarPagina(pagina)}>
              Tentar novamente
            </button>
          </div>
        )}

        {!carregando && !erro && tarefas.length === 0 && (
          <p className="mensagem">Nenhuma tarefa encontrada.</p>
        )}

        {!carregando && !erro && tarefas.length > 0 && (
          <>
            <div className="lista">
              {tarefas.map((tarefa) => (
                <article className="tarefa" key={tarefa.id}>
                  <div>
                    <h3>{tarefa.titulo}</h3>
                    <p>Prazo: {formatarData(tarefa.prazo)}</p>
                    <span className={tarefa.concluida ? "status concluida" : "status pendente"}>
                      {tarefa.concluida ? "Concluída" : "Pendente"}
                    </span>
                  </div>

                  <Link to={`/tarefas/${tarefa.id}`} className="link">
                    Ver detalhes
                  </Link>
                </article>
              ))}
            </div>

            <div className="paginacao">
              <button
                disabled={pagina <= 1}
                onClick={() => mudarPagina(pagina - 1)}
              >
                Anterior
              </button>

              <span>
                Página {pagina} de {totalPaginas}
              </span>

              <button
                disabled={pagina >= totalPaginas}
                onClick={() => mudarPagina(pagina + 1)}
              >
                Próxima
              </button>
            </div>
          </>
        )}
      </section>
    </main>
  );
}

function DetalhesTarefa() {
  const { id } = useParams();
  const [tarefa, setTarefa] = useState<TarefaDetalhe | null>(null);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState("");
  const [status, setStatus] = useState<number | null>(null);

  useEffect(() => {
    const controller = new AbortController();

    async function carregar() {
      setCarregando(true);
      setErro("");
      setTarefa(null);
      setStatus(null);

      try {
        const resultado = await buscarTarefa(
          Number(id),
          controller.signal
        );

        setTarefa(resultado);
      } catch (error) {
        if (error instanceof Error && error.name === "AbortError") return;

        if (error instanceof ApiError) {
          setStatus(error.status);
        }

        setErro(
          error instanceof Error
            ? error.message
            : "Não foi possível carregar os detalhes."
        );
      } finally {
        if (!controller.signal.aborted) {
          setCarregando(false);
        }
      }
    }

    if (id && Number(id) > 0) {
      carregar();
    } else {
      setErro("Identificador de tarefa inválido.");
      setCarregando(false);
    }

    return () => controller.abort();
  }, [id]);

  return (
    <main className="container">
      <header className="topo">
        <div>
          <h1>Detalhes da tarefa</h1>
          <p>Informações do registro selecionado</p>
        </div>

        <div>
          <Link to="/" className="link">Voltar</Link>
          <BotaoSair />
        </div>
      </header>

      <section className="painel">
        {carregando && <p className="mensagem">Carregando detalhes...</p>}

        {!carregando && erro && (
          <div className="erro">
            <strong>
              {status === 404 ? "Tarefa não encontrada." : "Erro ao consultar tarefa."}
            </strong>
            <p>{erro}</p>
          </div>
        )}

        {!carregando && tarefa && (
          <div className="detalhes">
            <h2>{tarefa.titulo}</h2>
            <p><strong>ID:</strong> {tarefa.id}</p>
            <p><strong>Prazo:</strong> {formatarData(tarefa.prazo)}</p>
            <p>
              <strong>Status:</strong>{" "}
              {tarefa.concluida ? "Concluída" : "Pendente"}
            </p>
            <p><strong>RowVersion:</strong> {tarefa.rowVersion}</p>
          </div>
        )}
      </section>
    </main>
  );
}

function App() {
  const [autenticado, setAutenticado] = useState(
    () => obterToken() !== null
  );

  function sair() {
    removerToken();
    setAutenticado(false);
  }

  return (
    <AuthContext.Provider value={{ autenticado, sair }}>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<Login />} />

          <Route
            path="/"
            element={
              <ProtecaoRota>
                <ListaTarefas />
              </ProtecaoRota>
            }
          />

          <Route
            path="/tarefas/:id"
            element={
              <ProtecaoRota>
                <DetalhesTarefa />
              </ProtecaoRota>
            }
          />

          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </BrowserRouter>
    </AuthContext.Provider>
  );
}

export default App;
