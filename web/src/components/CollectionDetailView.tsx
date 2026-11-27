import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  ArrowLeft,
  Download,
  Edit3,
  Play,
  Plus,
  RotateCcw,
  Search,
  Sparkles,
  Trash2,
  Upload,
} from 'lucide-react';
import { api } from '../api';
import type { CollectionDashboard, FlashcardItem, StudyCard } from '../types';
import { ModalDialog } from './ModalDialog';

interface CollectionDetailViewProps {
  collectionId: number;
  onBack: () => void;
  onStartStudy: (title: string, cards: StudyCard[]) => void;
  onNotify: (msg: string) => void;
}

export function CollectionDetailView({
  collectionId,
  onBack,
  onStartStudy,
  onNotify,
}: CollectionDetailViewProps) {
  const [dashboard, setDashboard] = useState<CollectionDashboard | null>(null);
  const [cards, setCards] = useState<FlashcardItem[]>([]);
  const [loading, setLoading] = useState(true);

  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('all');
  const [activeTag, setActiveTag] = useState<string>('');

  // Modals
  const [cardModalOpen, setCardModalOpen] = useState(false);
  const [editingCard, setEditingCard] = useState<FlashcardItem | null>(null);
  const [aiModalOpen, setAiModalOpen] = useState(false);
  const [aiMode, setAiMode] = useState<'topic' | 'document'>('topic');
  const [aiDifficulty, setAiDifficulty] = useState<'beginner' | 'intermediate' | 'advanced'>(
    'intermediate'
  );
  const [aiLoading, setAiLoading] = useState(false);

  const [importModalOpen, setImportModalOpen] = useState(false);
  const [importLoading, setImportLoading] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState<FlashcardItem | null>(null);
  const [explainingId, setExplainingId] = useState<number | null>(null);

  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [dash, list] = await Promise.all([
        api.collections.dashboard(collectionId),
        api.flashcards.listByCollection(collectionId, {
          search: search.trim() || undefined,
          tag: activeTag || undefined,
          status: statusFilter,
        }),
      ]);
      setDashboard(dash);
      setCards(list);
    } catch (err) {
      onNotify(err instanceof Error ? err.message : 'Không thể tải dữ liệu bộ thẻ.');
    } finally {
      setLoading(false);
    }
  }, [activeTag, collectionId, onNotify, search, statusFilter]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const launchStudy = async (cramAll: boolean) => {
    try {
      const queue = await api.study.byCollection(
        collectionId,
        cramAll,
        activeTag || undefined
      );
      onStartStudy(dashboard?.collectionName ?? 'Phiên học', queue);
    } catch (err) {
      onNotify(err instanceof Error ? err.message : 'Không thể bắt đầu phiên học.');
    }
  };

  const handleSaveCard = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    if (!form.checkValidity()) {
      form.querySelector<HTMLElement>(':invalid')?.focus();
      return;
    }

    const fd = new FormData(form);
    const payload = {
      question: String(fd.get('question') ?? '').trim(),
      answer: String(fd.get('answer') ?? '').trim(),
      hint: String(fd.get('hint') ?? '').trim() || undefined,
      explanation: String(fd.get('explanation') ?? '').trim() || undefined,
      tags: String(fd.get('tags') ?? '')
        .split(/[;,]/)
        .map((s) => s.trim())
        .filter(Boolean),
    };

    try {
      if (editingCard) {
        await api.flashcards.update(collectionId, editingCard.id, payload);
        onNotify('Đã cập nhật thẻ ghi nhớ.');
      } else {
        await api.flashcards.create(collectionId, payload);
        onNotify('Đã thêm thẻ mới.');
      }
      setCardModalOpen(false);
      setEditingCard(null);
      await loadData();
    } catch (err) {
      onNotify(err instanceof Error ? err.message : 'Không thể lưu thẻ.');
    }
  };

  const handleAiGenerate = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    if (!form.checkValidity()) {
      form.querySelector<HTMLElement>(':invalid')?.focus();
      return;
    }

    const fd = new FormData(form);
    const topic = String(fd.get('topic') ?? '').trim();
    const sourceText = String(fd.get('sourceText') ?? '').trim();
    const count = Number(fd.get('count') ?? 5);
    const language = String(fd.get('language') ?? 'vi');
    const tags = String(fd.get('tags') ?? '')
      .split(/[;,]/)
      .map((t) => t.trim())
      .filter(Boolean);

    setAiLoading(true);
    try {
      const created = await api.collections.generateAi(collectionId, {
        topic: topic || undefined,
        sourceText: sourceText || undefined,
        count,
        difficulty: aiDifficulty,
        language,
        tags,
      });
      onNotify(`Gemini đã tạo thành công ${created.length} thẻ mới!`);
      setAiModalOpen(false);
      await loadData();
    } catch (err) {
      onNotify(err instanceof Error ? err.message : 'Lỗi khi gọi Gemini AI.');
    } finally {
      setAiLoading(false);
    }
  };

  const handleImportSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const fd = new FormData(e.currentTarget);
    const content = String(fd.get('content') ?? '');
    const format = String(fd.get('format') ?? 'auto');
    const defaultTags = String(fd.get('defaultTags') ?? '')
      .split(/[;,]/)
      .map((s) => s.trim())
      .filter(Boolean);

    setImportLoading(true);
    try {
      const res = await api.collections.importCards(collectionId, {
        content,
        format,
        defaultTags,
      });
      onNotify(
        `Đã nhập ${res.importedCount} thẻ${res.skippedCount > 0 ? ` (bỏ qua ${res.skippedCount} dòng lỗi)` : ''}.`
      );
      setImportModalOpen(false);
      await loadData();
    } catch (err) {
      onNotify(err instanceof Error ? err.message : 'Không thể nhập dữ liệu.');
    } finally {
      setImportLoading(false);
    }
  };

  const handleConfirmDelete = async () => {
    if (!deleteTarget) return;
    try {
      await api.flashcards.remove(collectionId, deleteTarget.id);
      onNotify('Đã xóa thẻ.');
      setDeleteTarget(null);
      await loadData();
    } catch (err) {
      onNotify(err instanceof Error ? err.message : 'Không thể xóa thẻ.');
    }
  };

  const handleExplainCard = async (card: FlashcardItem) => {
    setExplainingId(card.id);
    try {
      await api.flashcards.explainAi(card.id, 'vi');
      onNotify('Đã tạo giải thích & mẹo nhớ bằng Gemini AI!');
      await loadData();
    } catch (err) {
      onNotify(err instanceof Error ? err.message : 'Không thể gọi Gemini AI.');
    } finally {
      setExplainingId(null);
    }
  };

  return (
    <div>
      <div className="section-header">
        <div style={{ display: 'flex', alignItems: 'center', gap: '0.85rem', flexWrap: 'wrap' }}>
          <button type="button" className="btn btn-secondary" onClick={onBack}>
            <ArrowLeft size={16} aria-hidden="true" />
            Bộ sưu tập
          </button>
          <div>
            <h1 style={{ margin: 0, fontSize: '1.45rem' }}>
              {dashboard?.collectionName ?? 'Đang tải...'}
            </h1>
            {dashboard?.description && (
              <p style={{ margin: '0.15rem 0 0', color: 'var(--text-muted)', fontSize: '0.9rem' }}>
                {dashboard.description}
              </p>
            )}
          </div>
        </div>

        <div style={{ display: 'flex', gap: '0.55rem', flexWrap: 'wrap' }}>
          <button
            type="button"
            className="btn btn-primary"
            onClick={() => launchStudy(false)}
            disabled={!dashboard || dashboard.dueToday === 0}
          >
            <Play size={16} aria-hidden="true" />
            Ôn thẻ đến hạn ({dashboard?.dueToday ?? 0})
          </button>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => launchStudy(true)}
            disabled={!dashboard || dashboard.totalCards === 0}
          >
            Ôn toàn bộ ({dashboard?.totalCards ?? 0})
          </button>
        </div>
      </div>

      {dashboard && (
        <div className="stats-grid">
          <div className="stat-card">
            <span className="stat-label">Tổng số thẻ</span>
            <span className="stat-value">{dashboard.totalCards}</span>
          </div>
          <div className="stat-card">
            <span className="stat-label">Đến hạn hôm nay</span>
            <span className="stat-value" style={{ color: 'var(--warn)' }}>
              {dashboard.dueToday}
            </span>
          </div>
          <div className="stat-card">
            <span className="stat-label">Đang học / Mới</span>
            <span className="stat-value">
              {dashboard.learningCards} / {dashboard.newCards}
            </span>
          </div>
          <div className="stat-card">
            <span className="stat-label">Thành thạo (&gt;21 ngày)</span>
            <span className="stat-value" style={{ color: 'var(--success)' }}>
              {dashboard.masteredCards}
            </span>
          </div>
        </div>
      )}

      <div className="toolbar-row">
        <button
          type="button"
          className="btn btn-primary"
          onClick={() => {
            setEditingCard(null);
            setCardModalOpen(true);
          }}
        >
          <Plus size={16} aria-hidden="true" />
          Thêm thẻ thủ công
        </button>

        <button
          type="button"
          className="btn btn-secondary"
          onClick={() => setAiModalOpen(true)}
        >
          <Sparkles size={16} aria-hidden="true" style={{ color: 'var(--brand)' }} />
          Tạo bằng Gemini AI
        </button>

        <button
          type="button"
          className="btn btn-secondary"
          onClick={() => setImportModalOpen(true)}
        >
          <Upload size={16} aria-hidden="true" />
          Nhập CSV / Anki
        </button>

        <button
          type="button"
          className="btn btn-secondary"
          onClick={() =>
            api.collections.downloadExport(
              collectionId,
              'csv',
              dashboard?.collectionName ?? 'flashcards'
            )
          }
        >
          <Download size={16} aria-hidden="true" />
          Xuất CSV
        </button>

        <button
          type="button"
          className="btn btn-secondary"
          onClick={() =>
            api.collections.downloadExport(
              collectionId,
              'anki',
              dashboard?.collectionName ?? 'flashcards'
            )
          }
        >
          <Download size={16} aria-hidden="true" />
          Xuất Anki (.txt)
        </button>
      </div>

      <search>
        <form
          className="toolbar-row"
          method="get"
          action="/collections/search"
          onSubmit={(e) => {
            e.preventDefault();
            void loadData();
          }}
        >
          <div className="search-box">
            <Search size={17} className="search-icon" aria-hidden="true" />
            <label htmlFor="card-search" className="visually-hidden">
              Tìm kiếm câu hỏi hoặc đáp án
            </label>
            <input
              id="card-search"
              name="search"
              type="search"
              placeholder="Tìm theo câu hỏi, đáp án, gợi ý..."
              value={search}
              spellCheck={false}
              enterKeyHint="search"
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>

          <div>
            <label htmlFor="status-filter" className="visually-hidden">
              Trạng thái thẻ
            </label>
            <select
              id="status-filter"
              name="status"
              value={statusFilter}
              onChange={(e) => setStatusFilter(e.target.value)}
            >
              <option value="all">Tất cả trạng thái</option>
              <option value="due">Đến hạn ôn</option>
              <option value="new">Thẻ mới</option>
              <option value="learning">Đang học</option>
              <option value="mastered">Thành thạo</option>
            </select>
          </div>
        </form>
      </search>

      {dashboard && dashboard.topTags.length > 0 && (
        <div className="badge-row" style={{ marginBlockEnd: '1.15rem' }}>
          {dashboard.topTags.map((t) => (
            <button
              key={t.tag}
              type="button"
              className="tag-chip"
              aria-pressed={activeTag === t.tag}
              onClick={() => setActiveTag((cur) => (cur === t.tag ? '' : t.tag))}
            >
              #{t.tag} ({t.count})
            </button>
          ))}
        </div>
      )}

      {loading ? (
        <p style={{ color: 'var(--text-muted)' }}>Đang tải danh sách thẻ...</p>
      ) : cards.length === 0 ? (
        <div className="empty-state">
          <h3>Chưa có thẻ nào phù hợp</h3>
          <p style={{ color: 'var(--text-muted)' }}>
            Hãy bấm <strong>Tạo bằng Gemini AI</strong> hoặc <strong>Nhập CSV / Anki</strong> để khởi tạo bộ thẻ cực nhanh!
          </p>
        </div>
      ) : (
        <div className="cards-list">
          {cards.map((card) => (
            <article key={card.id} className="flashcard-row">
              <div className="flashcard-qa">
                <div>
                  <div className="qa-label">Câu hỏi</div>
                  <div style={{ fontWeight: 600, whiteSpace: 'pre-line' }}>{card.question}</div>
                  {card.hint && (
                    <div style={{ fontSize: '0.84rem', color: 'var(--text-muted)', marginBlockStart: '0.35rem' }}>
                      💡 Gợi ý: {card.hint}
                    </div>
                  )}
                </div>
                <div>
                  <div className="qa-label">Đáp án</div>
                  <div style={{ whiteSpace: 'pre-line' }}>{card.answer}</div>
                </div>
              </div>

              {card.explanation && <div className="explanation-box">{card.explanation}</div>}

              <div
                style={{
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  flexWrap: 'wrap',
                  gap: '0.5rem',
                }}
              >
                <div className="badge-row">
                  <span className="badge">
                    Chu kỳ: {card.interval} ngày · Lặp: {card.repetitions}
                  </span>
                  {card.tags.map((t) => (
                    <span key={t} className="badge">
                      #{t}
                    </span>
                  ))}
                </div>

                <div style={{ display: 'flex', gap: '0.35rem', flexWrap: 'wrap' }}>
                  <button
                    type="button"
                    className="btn btn-ghost"
                    disabled={explainingId === card.id}
                    onClick={() => handleExplainCard(card)}
                  >
                    <Sparkles size={15} aria-hidden="true" />
                    {explainingId === card.id ? 'Đang tạo...' : 'AI Giải thích'}
                  </button>
                  <button
                    type="button"
                    className="btn btn-ghost"
                    onClick={() => {
                      setEditingCard(card);
                      setCardModalOpen(true);
                    }}
                  >
                    <Edit3 size={15} aria-hidden="true" />
                    Sửa
                  </button>
                  <button
                    type="button"
                    className="btn btn-ghost"
                    title="Đặt lại tiến độ SRS"
                    onClick={async () => {
                      await api.flashcards.resetSrs(card.id);
                      onNotify('Đã đặt lại tiến độ thẻ về Mới.');
                      await loadData();
                    }}
                  >
                    <RotateCcw size={15} aria-hidden="true" />
                    Reset
                  </button>
                  <button
                    type="button"
                    className="btn btn-ghost"
                    style={{ color: 'var(--danger)' }}
                    onClick={() => setDeleteTarget(card)}
                  >
                    <Trash2 size={15} aria-hidden="true" />
                    Xóa
                  </button>
                </div>
              </div>
            </article>
          ))}
        </div>
      )}

      {/* Modal: Create / Edit Flashcard */}
      <ModalDialog
        open={cardModalOpen}
        onClose={() => {
          setCardModalOpen(false);
          setEditingCard(null);
        }}
        title={editingCard ? 'Chỉnh sửa Flashcard' : 'Thêm Flashcard mới'}
      >
        <form
          key={editingCard ? `edit-${editingCard.id}` : 'create-card'}
          method="post"
          action="/flashcards"
          onSubmit={handleSaveCard}
          noValidate
        >
          <div className="field">
            <label htmlFor="fc-question">Câu hỏi *</label>
            <textarea
              id="fc-question"
              name="question"
              defaultValue={editingCard?.question ?? ''}
              required
              autoFocus
              aria-invalid="false"
              data-error="fc-question-err"
            />
            <div id="fc-question-err" className="error-msg">
              <span role="img" aria-label="Lỗi">
                ❌
              </span>{' '}
              Vui lòng nhập nội dung câu hỏi.
            </div>
          </div>

          <div className="field">
            <label htmlFor="fc-answer">Đáp án *</label>
            <textarea
              id="fc-answer"
              name="answer"
              defaultValue={editingCard?.answer ?? ''}
              required
              aria-invalid="false"
              data-error="fc-answer-err"
            />
            <div id="fc-answer-err" className="error-msg">
              <span role="img" aria-label="Lỗi">
                ❌
              </span>{' '}
              Vui lòng nhập đáp án chính xác.
            </div>
          </div>

          <div className="field">
            <label htmlFor="fc-hint">Gợi ý ngắn (tuỳ chọn)</label>
            <input
              id="fc-hint"
              name="hint"
              type="text"
              defaultValue={editingCard?.hint ?? ''}
            />
          </div>

          <div className="field">
            <label htmlFor="fc-explanation">Giải thích mở rộng / Mẹo nhớ (tuỳ chọn)</label>
            <textarea
              id="fc-explanation"
              name="explanation"
              defaultValue={editingCard?.explanation ?? ''}
              style={{ minHeight: '4.5rem' }}
            />
          </div>

          <div className="field">
            <label htmlFor="fc-tags">Thẻ phân loại (Tags)</label>
            <span id="fc-tags-hint" className="hint">
              Phân tách nhiều tag bằng dấu phẩy (ví dụ: xv6, memory, exam)
            </span>
            <input
              id="fc-tags"
              name="tags"
              type="text"
              defaultValue={editingCard?.tags.join(', ') ?? ''}
              aria-describedby="fc-tags-hint"
            />
          </div>

          <div className="modal-actions">
            <button
              type="button"
              className="btn btn-secondary"
              onClick={() => setCardModalOpen(false)}
            >
              Hủy
            </button>
            <button type="submit" className="btn btn-primary">
              {editingCard ? 'Lưu thay đổi' : 'Tạo thẻ'}
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Modal: Gemini AI Generator */}
      <ModalDialog
        open={aiModalOpen}
        onClose={() => setAiModalOpen(false)}
        title="✨ Tạo Flashcard bằng Gemini AI (Structured Outputs)"
      >
        <form method="post" action="/collections/generate" onSubmit={handleAiGenerate} noValidate>
          <fieldset className="radio-group">
            <legend>Nguồn tạo thẻ</legend>
            <div className="radio-options">
              <label className="radio-chip">
                <input
                  type="radio"
                  name="ai-mode"
                  value="topic"
                  checked={aiMode === 'topic'}
                  onChange={() => setAiMode('topic')}
                />
                Theo chủ đề
              </label>
              <label className="radio-chip">
                <input
                  type="radio"
                  name="ai-mode"
                  value="document"
                  checked={aiMode === 'document'}
                  onChange={() => setAiMode('document')}
                />
                Từ tài liệu / Ghi chú bài giảng
              </label>
            </div>
          </fieldset>

          {aiMode === 'topic' ? (
            <div className="field">
              <label htmlFor="ai-topic">Chủ đề muốn học *</label>
              <span id="ai-topic-hint" className="hint">
                Ví dụ: Virtual Memory trong xv6, Định lý CAP, Bất động từ tiếng Nhật N3...
              </span>
              <input
                id="ai-topic"
                name="topic"
                type="text"
                required
                autoFocus
                aria-describedby="ai-topic-hint"
                aria-invalid="false"
                data-error="ai-topic-err"
              />
              <div id="ai-topic-err" className="error-msg">
                <span role="img" aria-label="Lỗi">
                  ❌
                </span>{' '}
                Vui lòng nhập chủ đề cần tạo thẻ.
              </div>
            </div>
          ) : (
            <div className="field">
              <label htmlFor="ai-source">Nội dung tài liệu / Slide / Ghi chú *</label>
              <span id="ai-source-hint" className="hint">
                Dán đoạn văn bản bài giảng (tối đa 60.000 ký tự). Gemini sẽ chắt lọc các ý trọng tâm nhất.
              </span>
              <textarea
                id="ai-source"
                name="sourceText"
                required
                autoFocus
                style={{ minHeight: '9rem' }}
                aria-describedby="ai-source-hint"
                aria-invalid="false"
                data-error="ai-source-err"
              />
              <div id="ai-source-err" className="error-msg">
                <span role="img" aria-label="Lỗi">
                  ❌
                </span>{' '}
                Vui lòng dán nội dung tài liệu nguồn.
              </div>
            </div>
          )}

          <fieldset className="radio-group">
            <legend>Độ khó</legend>
            <div className="radio-options">
              <label className="radio-chip">
                <input
                  type="radio"
                  name="difficulty"
                  value="beginner"
                  checked={aiDifficulty === 'beginner'}
                  onChange={() => setAiDifficulty('beginner')}
                />
                Cơ bản
              </label>
              <label className="radio-chip">
                <input
                  type="radio"
                  name="difficulty"
                  value="intermediate"
                  checked={aiDifficulty === 'intermediate'}
                  onChange={() => setAiDifficulty('intermediate')}
                />
                Trung cấp
              </label>
              <label className="radio-chip">
                <input
                  type="radio"
                  name="difficulty"
                  value="advanced"
                  checked={aiDifficulty === 'advanced'}
                  onChange={() => setAiDifficulty('advanced')}
                />
                Nâng cao / Thi cử
              </label>
            </div>
          </fieldset>

          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '0.85rem' }}>
            <div className="field">
              <label htmlFor="ai-count">Số lượng thẻ (1–25)</label>
              <input
                id="ai-count"
                name="count"
                type="number"
                min={1}
                max={25}
                defaultValue={6}
                required
              />
            </div>

            <div className="field">
              <label htmlFor="ai-lang">Ngôn ngữ đầu ra</label>
              <select id="ai-lang" name="language" defaultValue="vi">
                <option value="vi">Tiếng Việt</option>
                <option value="en">English</option>
                <option value="ja">日本語</option>
                <option value="zh">中文</option>
                <option value="fr">Français</option>
                <option value="de">Deutsch</option>
              </select>
            </div>
          </div>

          <div className="field">
            <label htmlFor="ai-tags">Tags mặc định (tuỳ chọn)</label>
            <input id="ai-tags" name="tags" type="text" placeholder="ví dụ: midterm, chapter-3" />
          </div>

          <div className="modal-actions">
            <button
              type="button"
              className="btn btn-secondary"
              onClick={() => setAiModalOpen(false)}
            >
              Hủy
            </button>
            <button type="submit" className="btn btn-primary" disabled={aiLoading}>
              <Sparkles size={16} aria-hidden="true" />
              {aiLoading ? 'Gemini đang biên soạn...' : 'Sinh thẻ ngay'}
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Modal: Import CSV / Anki */}
      <ModalDialog
        open={importModalOpen}
        onClose={() => setImportModalOpen(false)}
        title="📥 Nhập thẻ hàng loạt (CSV hoặc Anki TSV)"
      >
        <form method="post" action="/collections/import" onSubmit={handleImportSubmit}>
          <div className="field">
            <label htmlFor="imp-file">Tải tệp .csv hoặc .txt (tuỳ chọn)</label>
            <input
              id="imp-file"
              type="file"
              accept=".csv,.tsv,.txt"
              onChange={async (e) => {
                const file = e.target.files?.[0];
                if (!file) return;
                const text = await file.text();
                const area = document.getElementById('imp-content') as HTMLTextAreaElement | null;
                if (area) area.value = text;
              }}
            />
          </div>

          <div className="field">
            <label htmlFor="imp-content">Nội dung CSV / Anki *</label>
            <span id="imp-hint" className="hint">
              CSV: Question,Answer,Hint,Explanation,Tags — hoặc Anki TSV (Front [Tab] Back [Tab] Tags).
            </span>
            <textarea
              id="imp-content"
              name="content"
              required
              style={{ minHeight: '8.5rem' }}
              aria-describedby="imp-hint"
            />
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '0.85rem' }}>
            <div className="field">
              <label htmlFor="imp-format">Định dạng</label>
              <select id="imp-format" name="format" defaultValue="auto">
                <option value="auto">Tự động nhận diện</option>
                <option value="csv">CSV (dấu phẩy)</option>
                <option value="anki">Anki / TSV (dấu Tab)</option>
              </select>
            </div>
            <div className="field">
              <label htmlFor="imp-tags">Gắn thêm Tag</label>
              <input id="imp-tags" name="defaultTags" type="text" placeholder="imported" />
            </div>
          </div>

          <div className="modal-actions">
            <button
              type="button"
              className="btn btn-secondary"
              onClick={() => setImportModalOpen(false)}
            >
              Hủy
            </button>
            <button type="submit" className="btn btn-primary" disabled={importLoading}>
              {importLoading ? 'Đang nhập...' : 'Nhập vào bộ thẻ'}
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Modal: Destructive Delete Confirmation (autofocus on safe Cancel action) */}
      <ModalDialog
        open={Boolean(deleteTarget)}
        onClose={() => setDeleteTarget(null)}
        title="Xác nhận xóa thẻ?"
      >
        <p style={{ marginTop: 0 }}>
          Bạn có chắc muốn xóa vĩnh viễn thẻ{' '}
          <strong>&ldquo;{deleteTarget?.question.slice(0, 80)}&rdquo;</strong>? Lịch sử ôn tập của thẻ này cũng sẽ bị xóa.
        </p>
        <div className="modal-actions">
          <button
            type="button"
            className="btn btn-secondary"
            autoFocus
            onClick={() => setDeleteTarget(null)}
          >
            Giữ lại
          </button>
          <button type="button" className="btn btn-danger" onClick={handleConfirmDelete}>
            Xóa thẻ
          </button>
        </div>
      </ModalDialog>
    </div>
  );
}
