import { useState, type FormEvent } from 'react';
import { Eye, EyeOff, Sparkles } from 'lucide-react';
import { api } from '../api';
import type { AuthResponse } from '../types';

interface AuthViewProps {
  onAuthenticated: (auth: AuthResponse) => void;
}

export function AuthView({ onAuthenticated }: AuthViewProps) {
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [showPassword, setShowPassword] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const switchMode = (next: 'login' | 'register') => {
    setMode(next);
    setError(null);
    setShowPassword(false);
  };

  const handleLoginSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    if (!form.checkValidity()) {
      form.querySelector<HTMLElement>(':invalid')?.focus();
      return;
    }
    const fd = new FormData(form);
    const email = String(fd.get('email') ?? '').trim();
    const password = String(fd.get('password') ?? '');

    setLoading(true);
    setError(null);
    try {
      const auth = await api.auth.login(email, password);
      onAuthenticated(auth);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Đăng nhập thất bại.');
    } finally {
      setLoading(false);
    }
  };

  const handleRegisterSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    if (!form.checkValidity()) {
      form.querySelector<HTMLElement>(':invalid')?.focus();
      return;
    }
    const fd = new FormData(form);
    const email = String(fd.get('email') ?? '').trim();
    const password = String(fd.get('password') ?? '');

    setLoading(true);
    setError(null);
    try {
      const auth = await api.auth.register(email, password);
      onAuthenticated(auth);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Đăng ký thất bại.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="auth-wrapper">
      <div style={{ textAlign: 'center', marginBlockEnd: '1.35rem' }}>
        <div className="brand-icon" style={{ marginInline: 'auto', marginBlockEnd: '0.6rem' }}>
          <Sparkles size={20} aria-hidden="true" />
        </div>
        <h1 style={{ margin: '0 0 0.3rem', fontSize: '1.45rem' }}>Memora AI Flashcards</h1>
        <p style={{ margin: 0, color: 'var(--text-muted)', fontSize: '0.9rem' }}>
          Ôn tập ngắt quãng FSRS-4.5 kết hợp tạo thẻ thông minh bằng Gemini
        </p>
      </div>

      <div className="auth-tabs" role="tablist" aria-label="Chế độ xác thực">
        <button
          type="button"
          role="tab"
          className="auth-tab"
          aria-selected={mode === 'login'}
          onClick={() => switchMode('login')}
        >
          Đăng nhập
        </button>
        <button
          type="button"
          role="tab"
          className="auth-tab"
          aria-selected={mode === 'register'}
          onClick={() => switchMode('register')}
        >
          Tạo tài khoản
        </button>
      </div>

      {error && (
        <div className="alert-banner" role="alert">
          {error}
        </div>
      )}

      {mode === 'login' ? (
        <form key="login-form" method="post" action="/auth/login" onSubmit={handleLoginSubmit} noValidate>
          <div className="field">
            <label htmlFor="signin-email">Email</label>
            <input
              id="signin-email"
              name="email"
              type="email"
              autoComplete="username"
              spellCheck={false}
              enterKeyHint="next"
              required
              aria-invalid="false"
              data-error="signin-email-error"
            />
            <div id="signin-email-error" className="error-msg">
              <span role="img" aria-label="Lỗi">
                ❌
              </span>{' '}
              Vui lòng nhập địa chỉ email hợp lệ (ví dụ: ban@example.com).
            </div>
          </div>

          <div className="field">
            <label htmlFor="signin-password">Mật khẩu</label>
            <div className="password-row">
              <input
                id="signin-password"
                name="password"
                type={showPassword ? 'text' : 'password'}
                autoComplete="current-password"
                enterKeyHint="done"
                required
                aria-invalid="false"
                data-error="signin-password-error"
              />
              <button
                type="button"
                className="password-toggle"
                aria-pressed={showPassword}
                aria-label={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                aria-describedby="signin-pw-warn"
                onClick={() => setShowPassword((v) => !v)}
              >
                {showPassword ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
              </button>
            </div>
            <span id="signin-pw-warn" className="visually-hidden">
              Lưu ý: thao tác này sẽ hiển thị mật khẩu trên màn hình.
            </span>
            <div id="signin-password-error" className="error-msg">
              <span role="img" aria-label="Lỗi">
                ❌
              </span>{' '}
              Vui lòng nhập mật khẩu của bạn.
            </div>
          </div>

          <button type="submit" className="btn btn-primary" style={{ width: '100%' }} disabled={loading}>
            {loading ? 'Đang đăng nhập...' : 'Đăng nhập'}
          </button>
        </form>
      ) : (
        <form key="register-form" method="post" action="/auth/register" onSubmit={handleRegisterSubmit} noValidate>
          <div className="field">
            <label htmlFor="signup-email">Email</label>
            <span id="signup-email-hint" className="hint">
              Dùng email thật để đăng nhập trên mọi thiết bị.
            </span>
            <input
              id="signup-email"
              name="email"
              type="email"
              autoComplete="username"
              spellCheck={false}
              enterKeyHint="next"
              required
              aria-invalid="false"
              aria-describedby="signup-email-hint"
              data-error="signup-email-error"
            />
            <div id="signup-email-error" className="error-msg">
              <span role="img" aria-label="Lỗi">
                ❌
              </span>{' '}
              Vui lòng nhập email đúng định dạng ban@example.com.
            </div>
          </div>

          <div className="field">
            <label htmlFor="signup-password">Mật khẩu mới</label>
            <span id="signup-pw-rules" className="hint">
              Tối thiểu 6 ký tự (khuyến khích dùng trình tạo mật khẩu của trình duyệt).
            </span>
            <div className="password-row">
              <input
                id="signup-password"
                name="password"
                type={showPassword ? 'text' : 'password'}
                autoComplete="new-password"
                minLength={6}
                enterKeyHint="done"
                required
                aria-invalid="false"
                aria-describedby="signup-pw-rules"
                data-error="signup-password-error"
              />
              <button
                type="button"
                className="password-toggle"
                aria-pressed={showPassword}
                aria-label={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                onClick={() => setShowPassword((v) => !v)}
              >
                {showPassword ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
              </button>
            </div>
            <div id="signup-password-error" className="error-msg">
              <span role="img" aria-label="Lỗi">
                ❌
              </span>{' '}
              Mật khẩu cần có ít nhất 6 ký tự.
            </div>
          </div>

          <button type="submit" className="btn btn-primary" style={{ width: '100%' }} disabled={loading}>
            {loading ? 'Đang tạo tài khoản...' : 'Tạo tài khoản'}
          </button>
        </form>
      )}
    </div>
  );
}
