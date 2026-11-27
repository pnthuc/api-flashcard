import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ArrowLeft,
  CheckCircle2,
  Lightbulb,
  RotateCcw,
  Sparkles,
  Volume2,
} from 'lucide-react';
import { api } from '../api';
import type { AiExplainResponse, StudyCard } from '../types';

interface StudySessionViewProps {
  title: string;
  cards: StudyCard[];
  onExit: () => void;
  onNotify: (msg: string) => void;
}

export function StudySessionView({
  title,
  cards: initialCards,
  onExit,
  onNotify,
}: StudySessionViewProps) {
  const [queue, setQueue] = useState<StudyCard[]>(initialCards);
  const [index, setIndex] = useState(0);
  const [flipped, setFlipped] = useState(false);
  const [showHint, setShowHint] = useState(false);
  const [algorithm, setAlgorithm] = useState<'FSRS' | 'SM2'>('FSRS');
  const [submitting, setSubmitting] = useState(false);
  const [reviewedCount, setReviewedCount] = useState(0);
  const [aiExplain, setAiExplain] = useState<AiExplainResponse | null>(null);
  const [loadingExplain, setLoadingExplain] = useState(false);

  const cardShownAtRef = useRef<number>(Date.now());

  const current = queue[index];
  const finished = index >= queue.length;

  useEffect(() => {
    cardShownAtRef.current = Date.now();
    setFlipped(false);
    setShowHint(false);
    setAiExplain(null);
  }, [index, queue]);

  const handleRate = useCallback(
    async (rating: 1 | 2 | 3 | 4) => {
      if (!current || submitting) return;
      setSubmitting(true);
      const durationMs = Math.max(200, Date.now() - cardShownAtRef.current);

      // Map 1..4 button to SM2 quality (1, 3, 4, 5) when SM2 is selected
      const effectiveRating =
        algorithm === 'SM2'
          ? rating === 1
            ? 1
            : rating === 2
              ? 3
              : rating === 3
                ? 4
                : 5
          : rating;

      try {
        await api.study.review(current.id, effectiveRating, algorithm, durationMs);
        setReviewedCount((c) => c + 1);

        // If user clicked "Again" (1), re-queue card at the end of current session for reinforcement
        if (rating === 1) {
          setQueue((prev) => [...prev, current]);
        }
        setIndex((i) => i + 1);
      } catch (err) {
        onNotify(err instanceof Error ? err.message : 'Không thể lưu kết quả ôn tập.');
      } finally {
        setSubmitting(false);
      }
    },
    [algorithm, current, onNotify, submitting]
  );

  const handleExplain = async () => {
    if (!current || loadingExplain) return;
    setLoadingExplain(true);
    try {
      const res = await api.flashcards.explainAi(current.id, 'vi');
      setAiExplain(res);
    } catch (err) {
      onNotify(err instanceof Error ? err.message : 'Không thể gọi AI giải thích.');
    } finally {
      setLoadingExplain(false);
    }
  };

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (
        e.target instanceof HTMLInputElement ||
        e.target instanceof HTMLTextAreaElement ||
        e.isComposing
      ) {
        return;
      }
      if (finished) return;

      if (e.code === 'Space' || e.key === 'Enter') {
        e.preventDefault();
        setFlipped((f) => !f);
      } else if (flipped && ['1', '2', '3', '4'].includes(e.key)) {
        e.preventDefault();
        void handleRate(Number(e.key) as 1 | 2 | 3 | 4);
      } else if (e.key.toLowerCase() === 'h' && current?.hint) {
        setShowHint((s) => !s);
      }
    };

    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [current, finished, flipped, handleRate]);

  if (queue.length === 0) {
    return (
      <div className="study-container">
        <div className="empty-state">
          <CheckCircle2 size={44} style={{ color: 'var(--success)', marginBlockEnd: '0.5rem' }} />
          <h2>Tuyệt vời! Không còn thẻ nào đến hạn.</h2>
          <p style={{ color: 'var(--text-muted)' }}>
            Bạn đã hoàn thành toàn bộ thẻ cần ôn hôm nay. Có thể bật chế độ Ôn toàn bộ trong bộ thẻ nếu muốn luyện thêm.
          </p>
          <button type="button" className="btn btn-primary" onClick={onExit}>
            Quay lại bảng điều khiển
          </button>
        </div>
      </div>
    );
  }

  if (finished) {
    return (
      <div className="study-container">
        <div className="empty-state">
          <CheckCircle2 size={48} style={{ color: 'var(--success)', marginBlockEnd: '0.5rem' }} />
          <h2>Hoàn thành phiên học!</h2>
          <p style={{ color: 'var(--text-muted)', marginBlockEnd: '1.5rem' }}>
            Bạn vừa hoàn thành <strong>{reviewedCount}</strong> lượt đánh giá bằng thuật toán{' '}
            <strong>{algorithm}</strong>.
          </p>
          <button type="button" className="btn btn-primary" onClick={onExit}>
            Hoàn tất & Xem thống kê
          </button>
        </div>
      </div>
    );
  }

  const preview = algorithm === 'FSRS' ? current.fsrsPreview : current.sm2Preview;
  const progressPct = Math.min(100, Math.round((index / queue.length) * 100));

  return (
    <div className="study-container">
      <div className="section-header">
        <button type="button" className="btn btn-secondary" onClick={onExit}>
          <ArrowLeft size={16} aria-hidden="true" />
          Kết thúc phiên
        </button>

        <div style={{ textAlign: 'center' }}>
          <strong>{title}</strong>
          <div style={{ fontSize: '0.82rem', color: 'var(--text-muted)' }}>
            Thẻ {index + 1} / {queue.length}
          </div>
        </div>

        <fieldset
          className="radio-group"
          style={{ margin: 0, padding: '0.3rem 0.6rem', display: 'flex', alignItems: 'center', gap: '0.5rem' }}
        >
          <legend className="visually-hidden">Thuật toán lặp lại ngắt quãng</legend>
          <label className="radio-chip" style={{ minHeight: '34px', padding: '0.2rem 0.55rem' }}>
            <input
              type="radio"
              name="srs-alg"
              value="FSRS"
              checked={algorithm === 'FSRS'}
              onChange={() => setAlgorithm('FSRS')}
            />
            FSRS-4.5
          </label>
          <label className="radio-chip" style={{ minHeight: '34px', padding: '0.2rem 0.55rem' }}>
            <input
              type="radio"
              name="srs-alg"
              value="SM2"
              checked={algorithm === 'SM2'}
              onChange={() => setAlgorithm('SM2')}
            />
            SM-2
          </label>
        </fieldset>
      </div>

      <div className="study-progress" role="progressbar" aria-valuenow={progressPct} aria-valuemin={0} aria-valuemax={100}>
        <div className="study-progress-fill" style={{ width: `${progressPct}%` }} />
      </div>

      <div className="flip-scene">
        <div
          className="flip-card"
          role="button"
          tabIndex={0}
          aria-expanded={flipped}
          onClick={() => setFlipped((f) => !f)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' || e.code === 'Space') {
              e.preventDefault();
              setFlipped((f) => !f);
            }
          }}
        >
          <div>
            <div style={{ display: 'flex', justifyContent: 'space-between', gap: '0.5rem', marginBlockEnd: '1rem', flexWrap: 'wrap' }}>
              <span className="badge" style={{ borderLeft: `3px solid ${current.collectionColor}` }}>
                {current.collectionName}
              </span>
              <div className="badge-row">
                {current.tags.map((t) => (
                  <span key={t} className="badge">
                    #{t}
                  </span>
                ))}
              </div>
            </div>

            <div className="qa-label">Câu hỏi</div>
            <div className="study-question">{current.question}</div>

            {showHint && current.hint && (
              <div
                style={{
                  marginBlockStart: '1rem',
                  padding: '0.65rem 0.85rem',
                  borderRadius: '0.6rem',
                  background: 'var(--bg-elevated)',
                  fontSize: '0.9rem',
                }}
              >
                💡 <strong>Gợi ý:</strong> {current.hint}
              </div>
            )}

            {flipped && (
              <div className="study-answer">
                <div className="qa-label">Đáp án</div>
                <div>{current.answer}</div>

                {(aiExplain || current.explanation) && (
                  <div className="explanation-box" style={{ marginBlockStart: '1rem', fontSize: '0.92rem' }}>
                    {aiExplain ? (
                      <>
                        <div>{aiExplain.explanation}</div>
                        <div style={{ marginBlockStart: '0.45rem' }}>
                          💡 <strong>Mẹo nhớ:</strong> {aiExplain.mnemonic}
                        </div>
                        <div style={{ marginBlockStart: '0.35rem' }}>
                          📌 <strong>Ví dụ:</strong> {aiExplain.example}
                        </div>
                      </>
                    ) : (
                      current.explanation
                    )}
                  </div>
                )}
              </div>
            )}
          </div>

          <div
            style={{
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              marginBlockStart: '1.5rem',
              fontSize: '0.82rem',
              color: 'var(--text-muted)',
              flexWrap: 'wrap',
              gap: '0.5rem',
            }}
            onClick={(e) => e.stopPropagation()}
          >
            <span>Nhấn phím Space hoặc chạm vào thẻ để lật</span>
            <div style={{ display: 'flex', gap: '0.45rem' }}>
              {current.hint && !flipped && (
                <button
                  type="button"
                  className="btn btn-secondary"
                  style={{ minHeight: '36px', padding: '0.3rem 0.7rem', fontSize: '0.82rem' }}
                  onClick={() => setShowHint((s) => !s)}
                >
                  <Lightbulb size={15} aria-hidden="true" />
                  {showHint ? 'Ẩn gợi ý' : 'Xem gợi ý (H)'}
                </button>
              )}
              {flipped && (
                <button
                  type="button"
                  className="btn btn-secondary"
                  style={{ minHeight: '36px', padding: '0.3rem 0.7rem', fontSize: '0.82rem' }}
                  disabled={loadingExplain}
                  onClick={handleExplain}
                >
                  <Sparkles size={15} aria-hidden="true" />
                  {loadingExplain ? 'AI đang phân tích...' : 'AI Giải thích sâu'}
                </button>
              )}
              <button
                type="button"
                className="btn btn-ghost"
                style={{ minHeight: '36px', padding: '0.3rem 0.55rem' }}
                title="Đọc câu hỏi / đáp án"
                aria-label="Đọc to nội dung thẻ"
                onClick={() => {
                  if ('speechSynthesis' in window) {
                    window.speechSynthesis.cancel();
                    const utter = new SpeechSynthesisUtterance(
                      flipped ? current.answer : current.question
                    );
                    window.speechSynthesis.speak(utter);
                  }
                }}
              >
                <Volume2 size={16} aria-hidden="true" />
              </button>
            </div>
          </div>
        </div>
      </div>

      {!flipped ? (
        <button
          type="button"
          className="btn btn-primary"
          style={{ width: '100%', minHeight: '52px', fontSize: '1rem' }}
          onClick={() => setFlipped(true)}
        >
          <RotateCcw size={18} aria-hidden="true" />
          Hiện đáp án (Space)
        </button>
      ) : (
        <div className="rating-grid" role="group" aria-label="Đánh giá mức độ ghi nhớ">
          <button
            type="button"
            className="rating-btn"
            data-tone="again"
            disabled={submitting}
            onClick={() => handleRate(1)}
          >
            <strong>1 · Quên</strong>
            <span>{preview.againLabel}</span>
          </button>
          <button
            type="button"
            className="rating-btn"
            data-tone="hard"
            disabled={submitting}
            onClick={() => handleRate(2)}
          >
            <strong>2 · Khó</strong>
            <span>{preview.hardLabel}</span>
          </button>
          <button
            type="button"
            className="rating-btn"
            data-tone="good"
            disabled={submitting}
            onClick={() => handleRate(3)}
          >
            <strong>3 · Nhớ tốt</strong>
            <span>{preview.goodLabel}</span>
          </button>
          <button
            type="button"
            className="rating-btn"
            data-tone="easy"
            disabled={submitting}
            onClick={() => handleRate(4)}
          >
            <strong>4 · Rất dễ</strong>
            <span>{preview.easyLabel}</span>
          </button>
        </div>
      )}
    </div>
  );
}
