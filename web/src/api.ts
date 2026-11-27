import type {
  AiExplainResponse,
  AuthResponse,
  CollectionDashboard,
  CollectionSummary,
  DashboardStats,
  FlashcardItem,
  ImportResultResponse,
  ReviewResponse,
  StudyCard,
  TagCount,
} from './types';

const API_BASE = import.meta.env.VITE_API_URL || '/api';

const STORAGE_AUTH_KEY = 'memora_auth_v2';

export function getStoredAuth(): AuthResponse | null {
  try {
    const raw = localStorage.getItem(STORAGE_AUTH_KEY);
    return raw ? (JSON.parse(raw) as AuthResponse) : null;
  } catch {
    return null;
  }
}

export function setStoredAuth(auth: AuthResponse | null): void {
  try {
    if (!auth) localStorage.removeItem(STORAGE_AUTH_KEY);
    else localStorage.setItem(STORAGE_AUTH_KEY, JSON.stringify(auth));
  } catch {
    // Ignore private mode storage restriction
  }
}

let refreshPromise: Promise<AuthResponse | null> | null = null;

async function tryRefreshToken(): Promise<AuthResponse | null> {
  const current = getStoredAuth();
  if (!current?.refreshToken) return null;

  if (!refreshPromise) {
    refreshPromise = fetch(`${API_BASE}/auth/refresh`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken: current.refreshToken }),
    })
      .then(async (res) => {
        if (!res.ok) {
          setStoredAuth(null);
          return null;
        }
        const next = (await res.json()) as AuthResponse;
        setStoredAuth(next);
        return next;
      })
      .catch(() => {
        setStoredAuth(null);
        return null;
      })
      .finally(() => {
        refreshPromise = null;
      });
  }

  return refreshPromise;
}

export class ApiError extends Error {
  status: number;
  constructor(message: string, status: number) {
    super(message);
    this.status = status;
  }
}

async function request<T>(
  path: string,
  init: RequestInit = {},
  retryOn401 = true
): Promise<T> {
  const auth = getStoredAuth();
  const headers = new Headers(init.headers);
  if (!headers.has('Content-Type') && init.body) {
    headers.set('Content-Type', 'application/json');
  }
  if (auth?.token) {
    headers.set('Authorization', `Bearer ${auth.token}`);
  }

  const res = await fetch(`${API_BASE}${path}`, { ...init, headers });

  if (res.status === 401 && retryOn401 && auth?.refreshToken && !path.startsWith('/auth/')) {
    const refreshed = await tryRefreshToken();
    if (refreshed) {
      return request<T>(path, init, false);
    }
    window.dispatchEvent(new CustomEvent('memora:unauthorized'));
  }

  if (!res.ok) {
    let msg = `Lỗi máy chủ (${res.status})`;
    try {
      const errBody = await res.json();
      if (errBody?.errors) {
        const flat = Object.values(errBody.errors).flat().join(' ');
        if (flat) msg = flat;
      } else if (errBody?.detail) {
        msg = errBody.detail;
      } else if (errBody?.message) {
        msg = errBody.message;
      }
    } catch {
      // Fallback status text
    }
    throw new ApiError(msg, res.status);
  }

  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export const api = {
  auth: {
    login: (email: string, password: string) =>
      request<AuthResponse>('/auth/login', {
        method: 'POST',
        body: JSON.stringify({ email, password }),
      }),
    register: (email: string, password: string) =>
      request<AuthResponse>('/auth/register', {
        method: 'POST',
        body: JSON.stringify({ email, password }),
      }),
    logout: async () => {
      const auth = getStoredAuth();
      if (auth?.refreshToken) {
        await fetch(`${API_BASE}/auth/logout`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ refreshToken: auth.refreshToken }),
        }).catch(() => {});
      }
      setStoredAuth(null);
    },
  },

  aiStatus: () => request<{ configured: boolean; model: string }>('/ai/status'),

  dashboard: {
    stats: () => request<DashboardStats>('/dashboard/stats'),
    tags: () => request<TagCount[]>('/tags'),
  },

  collections: {
    listWithCount: () => request<CollectionSummary[]>('/collections/with-count'),
    dashboard: (id: number) => request<CollectionDashboard>(`/collections/${id}/dashboard`),
    create: (data: { name: string; description?: string; color?: string }) =>
      request<CollectionSummary>('/collections', {
        method: 'POST',
        body: JSON.stringify(data),
      }),
    update: (id: number, data: { name: string; description?: string; color?: string }) =>
      request<CollectionSummary>(`/collections/${id}`, {
        method: 'PUT',
        body: JSON.stringify(data),
      }),
    remove: (id: number) =>
      request<{ message: string }>(`/collections/${id}`, { method: 'DELETE' }),
    importCards: (
      id: number,
      data: { content: string; format: string; defaultTags?: string[] }
    ) =>
      request<ImportResultResponse>(`/collections/${id}/import`, {
        method: 'POST',
        body: JSON.stringify(data),
      }),
    downloadExport: async (id: number, format: 'csv' | 'anki', fallbackName: string) => {
      const auth = getStoredAuth();
      const res = await fetch(`${API_BASE}/collections/${id}/export?format=${format}`, {
        headers: auth?.token ? { Authorization: `Bearer ${auth.token}` } : {},
      });
      if (!res.ok) throw new ApiError('Không thể xuất dữ liệu bộ thẻ.', res.status);
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = format === 'anki' ? `${fallbackName}-anki.txt` : `${fallbackName}.csv`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    },
    generateAi: (
      id: number,
      data: {
        topic?: string;
        sourceText?: string;
        count: number;
        difficulty: string;
        language: string;
        tags?: string[];
      }
    ) =>
      request<FlashcardItem[]>(`/collections/${id}/generate`, {
        method: 'POST',
        body: JSON.stringify({ ...data, saveToCollection: true }),
      }),
  },

  flashcards: {
    listByCollection: (
      collectionId: number,
      params?: { search?: string; tag?: string; status?: string }
    ) => {
      const qs = new URLSearchParams();
      if (params?.search) qs.set('search', params.search);
      if (params?.tag) qs.set('tag', params.tag);
      if (params?.status && params.status !== 'all') qs.set('status', params.status);
      const suffix = qs.toString() ? `?${qs.toString()}` : '';
      return request<FlashcardItem[]>(`/collections/${collectionId}/flashcards${suffix}`);
    },
    create: (
      collectionId: number,
      data: {
        question: string;
        answer: string;
        hint?: string;
        explanation?: string;
        tags?: string[];
      }
    ) =>
      request<FlashcardItem>(`/collections/${collectionId}/flashcards`, {
        method: 'POST',
        body: JSON.stringify(data),
      }),
    update: (
      collectionId: number,
      id: number,
      data: {
        question: string;
        answer: string;
        hint?: string;
        explanation?: string;
        tags?: string[];
      }
    ) =>
      request<FlashcardItem>(`/collections/${collectionId}/flashcards/${id}`, {
        method: 'PUT',
        body: JSON.stringify(data),
      }),
    remove: (collectionId: number, id: number) =>
      request<{ message: string }>(`/collections/${collectionId}/flashcards/${id}`, {
        method: 'DELETE',
      }),
    resetSrs: (id: number) =>
      request<FlashcardItem>(`/flashcards/${id}/reset`, { method: 'POST' }),
    explainAi: (id: number, language = 'vi') =>
      request<AiExplainResponse>(`/flashcards/${id}/explain`, {
        method: 'POST',
        body: JSON.stringify({ language, saveExplanation: true }),
      }),
  },

  study: {
    dueGlobal: (limit = 60, tag?: string) => {
      const qs = new URLSearchParams({ limit: String(limit) });
      if (tag) qs.set('tag', tag);
      return request<StudyCard[]>(`/study/due?${qs.toString()}`);
    },
    byCollection: (collectionId: number, cramAll = false, tag?: string) => {
      const qs = new URLSearchParams({ cramAll: String(cramAll), limit: '150' });
      if (tag) qs.set('tag', tag);
      return request<StudyCard[]>(`/collections/${collectionId}/study?${qs.toString()}`);
    },
    review: (
      cardId: number,
      rating: number,
      algorithm: 'FSRS' | 'SM2',
      durationMs?: number
    ) =>
      request<ReviewResponse>(`/flashcards/${cardId}/review`, {
        method: 'POST',
        body: JSON.stringify({ rating, algorithm, durationMs }),
      }),
  },
};
