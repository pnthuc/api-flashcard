import { useEffect, useState } from 'react';
import { Moon, Sun } from 'lucide-react';

function getSystemScheme(): 'light' | 'dark' {
  return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
}

function getStoredOverride(): 'light' | 'dark' | null {
  try {
    const val = localStorage.getItem('color-scheme');
    return val === 'light' || val === 'dark' ? val : null;
  } catch {
    return null;
  }
}

function applyMetaContent(value: string) {
  const meta = document.querySelector('meta[name="color-scheme"]');
  if (meta) meta.setAttribute('content', value);
}

export function ThemeToggle() {
  const [renderedScheme, setRenderedScheme] = useState<'light' | 'dark'>(() => {
    return getStoredOverride() ?? getSystemScheme();
  });

  useEffect(() => {
    const mql = window.matchMedia('(prefers-color-scheme: dark)');
    const handleSystemChange = () => {
      // Never remove stored override when system preference changes to coincide with it
      const stored = getStoredOverride();
      setRenderedScheme(stored ?? (mql.matches ? 'dark' : 'light'));
    };

    const handleStorage = (e: StorageEvent) => {
      if (e.key === 'color-scheme') {
        const next = e.newValue === 'light' || e.newValue === 'dark' ? e.newValue : null;
        applyMetaContent(next ?? 'light dark');
        setRenderedScheme(next ?? getSystemScheme());
      }
    };

    mql.addEventListener('change', handleSystemChange);
    window.addEventListener('storage', handleStorage);
    return () => {
      mql.removeEventListener('change', handleSystemChange);
      window.removeEventListener('storage', handleStorage);
    };
  }, []);

  const handleToggle = () => {
    const target: 'light' | 'dark' = renderedScheme === 'dark' ? 'light' : 'dark';
    const systemPref = getSystemScheme();

    try {
      if (target === systemPref) {
        // Reverting back to system preference instead of pinning literally
        localStorage.removeItem('color-scheme');
        applyMetaContent('light dark');
      } else {
        localStorage.setItem('color-scheme', target);
        applyMetaContent(target);
      }
    } catch {
      applyMetaContent(target);
    }

    setRenderedScheme(target);
  };

  return (
    <button
      type="button"
      className="btn btn-secondary"
      onClick={handleToggle}
      title={renderedScheme === 'dark' ? 'Chuyển sang giao diện sáng' : 'Chuyển sang giao diện tối'}
    >
      {renderedScheme === 'dark' ? (
        <>
          <Sun size={16} aria-hidden="true" />
          <span className="visually-hidden">Chuyển sang giao diện sáng</span>
        </>
      ) : (
        <>
          <Moon size={16} aria-hidden="true" />
          <span className="visually-hidden">Chuyển sang giao diện tối</span>
        </>
      )}
    </button>
  );
}
