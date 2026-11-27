import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  BookOpen,
  CheckCircle2,
  Clock,
  Edit3,
  Flame,
  FolderPlus,
  Layers,
  LogOut,
  Play,
  Search,
  Sparkles,
  Trash2,
} from 'lucide-react';
import { api, getStoredAuth, setStoredAuth } from './api';
import type {
  AuthResponse,
  CollectionSummary,
  DashboardStats,
  StudyCard,
  TagCount,
} from './types';
import { AuthView } from './components/AuthView';
import { CollectionDetailView } from './components/CollectionDetailView';
import { ModalDialog } from './components/ModalDialog';
import { StudySessionView } from './components/StudySessionView';
import { ThemeToggle } from './components/ThemeToggle';

const PRESET_COLORS = [
  '#4f46e5',
  '#0ea5e9',
  '#10b981',
  '#f59e0b',
  '#ec4899',
  '#8b5cf6',
  '#ef4444',
];

export function App() {
  const [auth, setAuth] = useState<AuthResponse | null>(() => getStoredAuth());
  const [aiInfo, setAiInfo] = useState<{ configured: boolean; model: string } | null>(null);

  const [stats, setStats] = useState<DashboardStats | null>(null);
  const [collections, setCollections] = useState<CollectionSummary[]>([]);
  const [tags, setTags] = useState<TagCount[]>([]);
  const [deckSearch, setDeckSearch] = useState('');

  // Navigation state
  const [selectedCollectionId, setSelectedCollectionId] = useState<number | null>(null);
  const [studySession, setStudySession] = useState<{
    title: string;
    cards: StudyCard[];
  } | null>(null);

  // Deck Modals
  const [deckModalOpen, setDeckModalOpen] = useState(false);
  const [editingDeck, setEditingDeck] = useState<CollectionSummary | null>(null);
  const [selectedColor, setSelectedColor] = useState('#4f46e5');
  const [deleteDeckTarget, setDeleteDeckTarget] = useState<CollectionSummary | null>(null);

  // Live polite status toast
  const [toast, setToast] = useState<string | null>(null);

  const notify = useCallback((msg: string) => {
    setToast(msg);
  }, []);

  useEffect(() => {
    if (!toast) return;
    const t = setTimeout(() => setToast(null), 3800);
    return () => clearTimeout(t);
  }, [toast]);

  useEffect(() => {
    const onUnauthorized = () => {
      setAuth(null);
      setStudySession(null);
      setSelectedCollectionId(null);
    };
    window.addEventListener('memora:unauthorized', onUnauthorized);
    return () => window.removeEventListener('memora:unauthorized', onUnauthorized);
  }, []);

  const loadOverview = useCallback(async () => {
    if (!auth) return;
    try {
      const [s, cols, allTags, ai] = await Promise.all([
        api.dashboard.stats(),
        api.collections.listWithCount(),
        api.dashboard.tags(),
        api.aiStatus().catch(() => null),
      ]);
      setStats(s);
      setCollections(cols);
      setTags(allTags);
      if (ai) setAiInfo(ai);
    } catch (err) {
      notify(err instanceof Error ? err.message : 'Không thể tải dữ liệu tổng quan.');
    }
  }, [auth, notify]);

  useEffect(() => {
    void loadOverview();
  }, [loadOverview]);

  const handleAuthenticated = (nextAuth: AuthResponse) => {
    setStoredAuth(nextAuth);
    setAuth(nextAuth);
  };

  const handleLogout = async () => {
    await api.auth.logout();
    setAuth(null);
    setSelectedCollectionId(null);
    setStudySession(null);
  };

  const handleStartGlobalDue = async (tag?: string) => {
    try {
      const due = await api.study.dueGlobal(80, tag);
      setStudySession({
        title: tag ? `Ôn theo tag #${tag}` : 'Ôn tập tất cả thẻ đến hạn',
        cards: due,
      });
    } catch (err) {
      notify(err instanceof Error ? err.message : 'Không thể tải hàng đợi ôn tập.');
    }
  };

  const handleSaveDeck = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    if (!form.checkValidity()) {
      form.querySelector<HTMLElement>(':invalid')?.focus();
      return;
    }

    const fd = new FormData(form);
    const name = String(fd.get('name') ?? '').trim();
    const description = String(fd.get('description') ?? '').trim() || undefined;

    try {
      if (editingDeck) {
        await api.collections.update(editingDeck.id, {
          name,
          description,
          color: selectedColor,
        });
        notify('Đã cập nhật bộ thẻ.');
      } else {
        await api.collections.create({
          name,
          description,
          color: selectedColor,
        });
        notify('Đã tạo bộ thẻ mới.');
      }
      setDeckModalOpen(false);
      setEditingDeck(null);
      await loadOverview();
    } catch (err) {
      notify(err instanceof Error ? err.message : 'Không thể lưu bộ thẻ.');
    }
  };

  const handleConfirmDeleteDeck = async () => {
    if (!deleteDeckTarget) return;
    try {
      await api.collections.remove(deleteDeckTarget.id);
      notify(`Đã xóa bộ thẻ "${deleteDeckTarget.name}".`);
      setDeleteDeckTarget(null);
      await loadOverview();
    } catch (err) {
      notify(err instanceof Error ? err.message : 'Không thể xóa bộ thẻ.');
    }
  };

  if (!auth) {
    return (
      <div className="app-shell">
        <header className="topbar">
          <div className="brand-mark">
            <span className="brand-icon">
              <Sparkles size={18} aria-hidden="true" />
            </span>
            <span>Memora AI</span>
          </div>
          <ThemeToggle />
        </header>
        <main>
          <AuthView onAuthenticated={handleAuthenticated} />
        </main>
      </div>
    );
  }

  const filteredCollections = collections.filter((c) => {
    if (!deckSearch.trim()) return true;
    const q = deckSearch.toLowerCase();
    return (
      c.name.toLowerCase().includes(q) ||
      (c.description?.toLowerCase().includes(q) ?? false)
    );
  });

  const maxDailyCount = Math.max(
    1,
    ...(stats?.dailyActivity.map((d) => d.count) ?? [1])
  );

  return (
    <div className="app-shell">
      <header className="topbar">
        <button
          type="button"
          className="brand-mark"
          onClick={() => {
            setStudySession(null);
            setSelectedCollectionId(null);
            void loadOverview();
          }}
        >
          <span className="brand-icon">
            <Sparkles size={18} aria-hidden="true" />
          </span>
          <span>Memora AI</span>
        </button>

        <div className="topbar-actions">
          {aiInfo && (
            <span className="ai-pill" title={aiInfo.configured ? 'Gemini sẵn sàng' : 'Chưa đặt GEMINI_API_KEY'}>
              {aiInfo.configured ? `✨ ${aiInfo.model}` : '⚠️ Gemini chưa cấu hình key'}
            </span>
          )}
          <span style={{ fontSize: '0.86rem', color: 'var(--text-muted)' }}>{auth.email}</span>
          <ThemeToggle />
          <button type="button" className="btn btn-secondary" onClick={handleLogout}>
            <LogOut size={16} aria-hidden="true" />
            Đăng xuất
          </button>
        </div>
      </header>

      <main>
        {studySession ? (
          <StudySessionView
            title={studySession.title}
            cards={studySession.cards}
            onNotify={notify}
            onExit={() => {
              setStudySession(null);
              void loadOverview();
            }}
          />
        ) : selectedCollectionId !== null ? (
          <CollectionDetailView
            collectionId={selectedCollectionId}
            onBack={() => {
              setSelectedCollectionId(null);
              void loadOverview();
            }}
            onStartStudy={(title, cards) => setStudySession({ title, cards })}
            onNotify={notify}
          />
        ) : (
          <>
            <div className="section-header">
              <div>
                <h1 style={{ margin: 0, fontSize: '1.55rem' }}>Không gian ôn tập của bạn</h1>
                <p style={{ margin: '0.2rem 0 0', color: 'var(--text-muted)', fontSize: '0.92rem' }}>
                  Duy trì chuỗi học mỗi ngày với FSRS-4.5 và trợ lý tạo thẻ Gemini
                </p>
              </div>

              <div style={{ display: 'flex', gap: '0.6rem', flexWrap: 'wrap' }}>
                <button
                  type="button"
                  className="btn btn-primary"
                  disabled={!stats || stats.dueToday === 0}
                  onClick={() => handleStartGlobalDue()}
                >
                  <Play size={16} aria-hidden="true" />
                  Học ngay ({stats?.dueToday ?? 0} thẻ đến hạn)
                </button>
                <button
                  type="button"
                  className="btn btn-secondary"
                  onClick={() => {
                    setEditingDeck(null);
                    setSelectedColor('#4f46e5');
                    setDeckModalOpen(true);
                  }}
                >
                  <FolderPlus size={16} aria-hidden="true" />
                  Tạo bộ thẻ mới
                </button>
              </div>
            </div>

            {stats && (
              <>
                <div className="stats-grid">
                  <div className="stat-card">
                    <span className="stat-label">
                      <Flame size={16} style={{ color: '#f97316' }} aria-hidden="true" />
                      Chuỗi ngày học (Streak)
                    </span>
                    <span className="stat-value">{stats.currentStreak} ngày</span>
                    <span className="stat-sub">
                      Kỷ lục: {stats.longestStreak} ngày · Hôm nay đã ôn {stats.reviewedToday} lượt
                    </span>
                  </div>

                  <div className="stat-card">
                    <span className="stat-label">
                      <Clock size={16} style={{ color: 'var(--warn)' }} aria-hidden="true" />
                      Cần ôn hôm nay
                    </span>
                    <span className="stat-value" style={{ color: 'var(--warn)' }}>
                      {stats.dueToday}
                    </span>
                    <span className="stat-sub">
                      Trên tổng số {stats.totalCards} thẻ ({stats.totalCollections} bộ)
                    </span>
                  </div>

                  <div className="stat-card">
                    <span className="stat-label">
                      <BookOpen size={16} style={{ color: 'var(--brand)' }} aria-hidden="true" />
                      Đang học &amp; Thẻ mới
                    </span>
                    <span className="stat-value">
                      {stats.learningCards} / {stats.newCards}
                    </span>
                    <span className="stat-sub">Đang củng cố trí nhớ ngắn hạn</span>
                  </div>

                  <div className="stat-card">
                    <span className="stat-label">
                      <CheckCircle2 size={16} style={{ color: 'var(--success)' }} aria-hidden="true" />
                      Thành thạo dài hạn
                    </span>
                    <span className="stat-value" style={{ color: 'var(--success)' }}>
                      {stats.masteredCards}
                    </span>
                    <span className="stat-sub">Chu kỳ lặp lại &gt; 21 ngày</span>
                  </div>
                </div>

                <section className="activity-panel" aria-label="Biểu đồ hoạt động 14 ngày gần nhất">
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <strong style={{ fontSize: '0.95rem' }}>Nhịp độ ôn tập 14 ngày qua</strong>
                    <span style={{ fontSize: '0.82rem', color: 'var(--text-muted)' }}>
                      Tổng hôm nay: {stats.reviewedToday} lượt
                    </span>
                  </div>
                  <div className="activity-bars">
                    {stats.dailyActivity.map((day) => {
                      const heightPct =
                        day.count === 0 ? 8 : Math.max(16, Math.round((day.count / maxDailyCount) * 100));
                      return (
                        <div
                          key={day.date}
                          className="activity-col"
                          title={`${day.date}: ${day.count} lượt ôn`}
                        >
                          <div
                            className="activity-bar"
                            data-active={day.count > 0}
                            style={{ height: `${heightPct}%` }}
                          />
                          <span className="activity-date">{day.date.slice(8)}</span>
                        </div>
                      );
                    })}
                  </div>
                </section>
              </>
            )}

            {tags.length > 0 && (
              <div style={{ marginBlockEnd: '1.25rem' }}>
                <div style={{ fontSize: '0.82rem', fontWeight: 700, color: 'var(--text-muted)', marginBlockEnd: '0.4rem' }}>
                  ÔN NHANH THEO CHỦ ĐỀ (TAGS)
                </div>
                <div className="badge-row">
                  {tags.slice(0, 12).map((t) => (
                    <button
                      key={t.tag}
                      type="button"
                      className="tag-chip"
                      onClick={() => handleStartGlobalDue(t.tag)}
                    >
                      #{t.tag} ({t.count})
                    </button>
                  ))}
                </div>
              </div>
            )}

            <div className="section-header">
              <h2 style={{ margin: 0, fontSize: '1.2rem', display: 'flex', alignItems: 'center', gap: '0.45rem' }}>
                <Layers size={19} aria-hidden="true" />
                Bộ sưu tập Flashcard ({filteredCollections.length})
              </h2>
            </div>

            <search>
              <form
                className="toolbar-row"
                method="get"
                action="/collections"
                onSubmit={(e) => e.preventDefault()}
              >
                <div className="search-box">
                  <Search size={17} className="search-icon" aria-hidden="true" />
                  <label htmlFor="deck-search" className="visually-hidden">
                    Tìm bộ thẻ
                  </label>
                  <input
                    id="deck-search"
                    name="q"
                    type="search"
                    placeholder="Lọc nhanh bộ thẻ theo tên hoặc mô tả..."
                    value={deckSearch}
                    spellCheck={false}
                    enterKeyHint="search"
                    onChange={(e) => setDeckSearch(e.target.value)}
                  />
                </div>
              </form>
            </search>

            {filteredCollections.length === 0 ? (
              <div className="empty-state">
                <h3>Chưa có bộ thẻ nào</h3>
                <p style={{ color: 'var(--text-muted)' }}>
                  Tạo bộ thẻ đầu tiên rồi dùng Gemini AI sinh câu hỏi tự động từ chủ đề hoặc bài giảng của bạn!
                </p>
                <button
                  type="button"
                  className="btn btn-primary"
                  onClick={() => {
                    setEditingDeck(null);
                    setDeckModalOpen(true);
                  }}
                >
                  <FolderPlus size={16} aria-hidden="true" />
                  Tạo bộ thẻ đầu tiên
                </button>
              </div>
            ) : (
              <div className="deck-grid">
                {filteredCollections.map((col) => (
                  <article key={col.id} className="deck-card">
                    <div className="deck-strip" style={{ backgroundColor: col.color }} />
                    <div className="deck-body">
                      <div className="deck-title-row">
                        <h3 className="deck-title">{col.name}</h3>
                        <div style={{ display: 'flex', gap: '0.2rem' }}>
                          <button
                            type="button"
                            className="btn btn-ghost"
                            aria-label={`Chỉnh sửa bộ thẻ ${col.name}`}
                            onClick={() => {
                              setEditingDeck(col);
                              setSelectedColor(col.color || '#4f46e5');
                              setDeckModalOpen(true);
                            }}
                          >
                            <Edit3 size={15} aria-hidden="true" />
                          </button>
                          <button
                            type="button"
                            className="btn btn-ghost"
                            style={{ color: 'var(--danger)' }}
                            aria-label={`Xóa bộ thẻ ${col.name}`}
                            onClick={() => setDeleteDeckTarget(col)}
                          >
                            <Trash2 size={15} aria-hidden="true" />
                          </button>
                        </div>
                      </div>

                      <p className="deck-desc">
                        {col.description || 'Chưa có mô tả cho bộ thẻ này.'}
                      </p>

                      <div className="badge-row" style={{ marginTop: 'auto' }}>
                        <span className="badge">{col.totalCount} thẻ</span>
                        {col.dueTodayCount > 0 && (
                          <span className="badge badge-due">{col.dueTodayCount} đến hạn</span>
                        )}
                        {col.masteredCount > 0 && (
                          <span className="badge badge-mastered">
                            {col.masteredCount} thành thạo
                          </span>
                        )}
                      </div>
                    </div>

                    <div className="deck-footer">
                      <button
                        type="button"
                        className="btn btn-primary"
                        style={{ flex: 1 }}
                        disabled={col.dueTodayCount === 0}
                        onClick={async () => {
                          const queue = await api.study.byCollection(col.id, false);
                          setStudySession({ title: col.name, cards: queue });
                        }}
                      >
                        <Play size={15} aria-hidden="true" />
                        Ôn tập ({col.dueTodayCount})
                      </button>
                      <button
                        type="button"
                        className="btn btn-secondary"
                        style={{ flex: 1 }}
                        onClick={() => setSelectedCollectionId(col.id)}
                      >
                        Quản lý thẻ
                      </button>
                    </div>
                  </article>
                ))}
              </div>
            )}
          </>
        )}
      </main>

      {/* Modal: Create / Edit Collection */}
      <ModalDialog
        open={deckModalOpen}
        onClose={() => {
          setDeckModalOpen(false);
          setEditingDeck(null);
        }}
        title={editingDeck ? 'Chỉnh sửa bộ thẻ' : 'Tạo bộ thẻ mới'}
      >
        <form
          key={editingDeck ? `deck-${editingDeck.id}` : 'new-deck'}
          method="post"
          action="/collections"
          onSubmit={handleSaveDeck}
          noValidate
        >
          <div className="field">
            <label htmlFor="deck-name">Tên bộ thẻ *</label>
            <input
              id="deck-name"
              name="name"
              type="text"
              maxLength={100}
              defaultValue={editingDeck?.name ?? ''}
              required
              autoFocus
              aria-invalid="false"
              data-error="deck-name-err"
            />
            <div id="deck-name-err" className="error-msg">
              <span role="img" aria-label="Lỗi">
                ❌
              </span>{' '}
              Vui lòng nhập tên bộ thẻ (tối đa 100 ký tự).
            </div>
          </div>

          <div className="field">
            <label htmlFor="deck-desc">Mô tả mục tiêu học tập (tuỳ chọn)</label>
            <textarea
              id="deck-desc"
              name="description"
              maxLength={500}
              defaultValue={editingDeck?.description ?? ''}
              style={{ minHeight: '5rem' }}
            />
          </div>

          <fieldset className="radio-group">
            <legend>Màu nhấn nhận diện</legend>
            <div className="radio-options">
              {PRESET_COLORS.map((hex) => (
                <label
                  key={hex}
                  className="radio-chip"
                  style={{ padding: '0.35rem 0.65rem', minHeight: '38px' }}
                >
                  <input
                    type="radio"
                    name="color"
                    value={hex}
                    checked={selectedColor === hex}
                    onChange={() => setSelectedColor(hex)}
                  />
                  <span
                    aria-hidden="true"
                    style={{
                      width: '14px',
                      height: '14px',
                      borderRadius: '999px',
                      backgroundColor: hex,
                      display: 'inline-block',
                    }}
                  />
                </label>
              ))}
            </div>
          </fieldset>

          <div className="modal-actions">
            <button
              type="button"
              className="btn btn-secondary"
              onClick={() => setDeckModalOpen(false)}
            >
              Hủy
            </button>
            <button type="submit" className="btn btn-primary">
              {editingDeck ? 'Lưu thay đổi' : 'Tạo bộ thẻ'}
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Modal: Delete Collection Confirmation */}
      <ModalDialog
        open={Boolean(deleteDeckTarget)}
        onClose={() => setDeleteDeckTarget(null)}
        title="Xóa bộ thẻ?"
      >
        <p style={{ marginTop: 0 }}>
          Bạn có chắc muốn xóa bộ thẻ <strong>&ldquo;{deleteDeckTarget?.name}&rdquo;</strong> cùng toàn bộ{' '}
          <strong>{deleteDeckTarget?.totalCount ?? 0}</strong> thẻ bên trong không?
        </p>
        <div className="modal-actions">
          <button
            type="button"
            className="btn btn-secondary"
            autoFocus
            onClick={() => setDeleteDeckTarget(null)}
          >
            Giữ lại
          </button>
          <button type="button" className="btn btn-danger" onClick={handleConfirmDeleteDeck}>
            Xóa vĩnh viễn
          </button>
        </div>
      </ModalDialog>

      {toast && (
        <div className="toast-status" role="status" aria-live="polite">
          {toast}
        </div>
      )}
    </div>
  );
}
