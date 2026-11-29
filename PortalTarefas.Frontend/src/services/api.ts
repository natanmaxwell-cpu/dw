const API_URL = import.meta.env.VITE_API_URL || "http://localhost:5034";

export interface Tarefa {
  id: number;
  titulo: string;
  concluida: boolean;
  prazo: string;
}

export interface TarefaDetalhe extends Tarefa {
  rowVersion: string;
}

export interface TarefaPaginada {
  pagina: number;
  tamanho: number;
  totalRegistros: number;
  totalPaginas: number;
  dados: Tarefa[];
}

export interface RespostaLogin {
  tokenType: string;
  accessToken: string;
  refreshToken: string;
  expiresIn: number;
}

export class ApiError extends Error {
  status: number;

  constructor(message: string, status: number) {
    super(message);
    this.status = status;
  }
}

export function salvarToken(token: string) {
  sessionStorage.setItem("accessToken", token);
}

export function obterToken(): string | null {
  return sessionStorage.getItem("accessToken");
}

export function removerToken() {
  sessionStorage.removeItem("accessToken");
}

async function tratarResposta<T>(response: Response): Promise<T> {
  if (!response.ok) {
    let mensagem = "Ocorreu um erro na comunicação com a API.";

    try {
      const problema = await response.json();
      mensagem = problema.detail || problema.title || mensagem;
    } catch {
      mensagem = response.statusText || mensagem;
    }

    throw new ApiError(mensagem, response.status);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json() as Promise<T>;
}

function obterCabecalhos(): HeadersInit {
  const token = obterToken();

  return token
    ? { Authorization: `Bearer ${token}` }
    : {};
}

export async function entrar(
  email: string,
  password: string
): Promise<RespostaLogin> {
  const response = await fetch(`${API_URL}/login`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json"
    },
    body: JSON.stringify({
      email,
      password,
      useCookies: false
    })
  });

  const resultado = await tratarResposta<RespostaLogin>(response);

  salvarToken(resultado.accessToken);

  return resultado;
}

export async function listarTarefas(
  pagina: number,
  tamanho: number,
  signal?: AbortSignal
): Promise<TarefaPaginada> {
  const response = await fetch(
    `${API_URL}/api/tarefas?pagina=${pagina}&tamanho=${tamanho}`,
    {
      signal,
      headers: obterCabecalhos()
    }
  );

  return tratarResposta<TarefaPaginada>(response);
}

export async function buscarTarefa(
  id: number,
  signal?: AbortSignal
): Promise<TarefaDetalhe> {
  const response = await fetch(`${API_URL}/api/tarefas/${id}`, {
    signal,
    headers: obterCabecalhos()
  });

  return tratarResposta<TarefaDetalhe>(response);
}
