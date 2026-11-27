/**
 * Synchronizes ARIA attributes (aria-invalid & dynamic aria-describedby error linking)
 * with native CSS :user-invalid, plus a WeakMap fallback when :user-invalid is unavailable.
 */
let initialized = false;

export function initAccessibleFormValidation(): void {
  if (initialized || typeof document === 'undefined') return;
  initialized = true;

  const supportsUserInvalid =
    typeof CSS !== 'undefined' && CSS.supports?.('selector(:user-invalid)');

  const linkError = (el: HTMLElement, shown: boolean) => {
    const errorId = el.dataset.error;
    if (!errorId) return;
    const ids = (el.getAttribute('aria-describedby') || '')
      .split(/\s+/)
      .filter((id) => id && id !== errorId);
    if (shown) ids.push(errorId);
    if (ids.length) el.setAttribute('aria-describedby', ids.join(' '));
    else el.removeAttribute('aria-describedby');
  };

  const announcer = document.createElement('div');
  announcer.setAttribute('aria-live', 'polite');
  announcer.className = 'visually-hidden';
  document.body.append(announcer);

  let announceTimer: ReturnType<typeof setTimeout> | undefined;
  let announcedField: Element | null = null;
  const flagged = new WeakSet<Element>();
  const announced = new WeakSet<Element>();
  const dirtyFallback = new WeakMap<Element, { interacted: boolean; blurred: boolean }>();

  const announceError = (el: HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement) => {
    const errId = el.dataset.error;
    const errNode = errId ? document.getElementById(errId) : null;
    if (!errNode) return;
    const labelText = el.labels?.[0]?.textContent?.trim();
    const prefix = labelText ? `${labelText}: ` : '';
    clearTimeout(announceTimer);
    announcer.textContent = '';
    announcedField = el;
    announceTimer = setTimeout(() => {
      announcer.textContent = `${prefix}${errNode.textContent?.trim() ?? ''}`;
    }, 500);
  };

  const syncField = (target: EventTarget | null, shouldAnnounce = false) => {
    if (
      !(
        target instanceof HTMLInputElement ||
        target instanceof HTMLTextAreaElement ||
        target instanceof HTMLSelectElement
      )
    ) {
      return;
    }

    let isUserInvalid = false;
    if (supportsUserInvalid) {
      isUserInvalid = target.matches(':user-invalid');
    } else {
      const state = dirtyFallback.get(target);
      isUserInvalid = Boolean(state?.interacted && state?.blurred && !target.validity.valid);
      target.classList.toggle('user-invalid-fallback', isUserInvalid);
    }

    if (isUserInvalid) {
      if (shouldAnnounce && !announced.has(target)) {
        announceError(target);
        announced.add(target);
      }
      target.setAttribute('aria-invalid', 'true');
      linkError(target, true);
      flagged.add(target);
    } else if (flagged.has(target) || target.getAttribute('aria-invalid') !== 'true') {
      target.setAttribute('aria-invalid', 'false');
      linkError(target, false);
      flagged.delete(target);
      announced.delete(target);
      if (announcedField === target) {
        clearTimeout(announceTimer);
        announcer.textContent = '';
      }
    }
  };

  document.addEventListener(
    'blur',
    (e) => {
      if (e.target instanceof Element) {
        const s = dirtyFallback.get(e.target) ?? { interacted: false, blurred: false };
        s.blurred = true;
        dirtyFallback.set(e.target, s);
      }
      syncField(e.target, true);
    },
    true
  );

  document.addEventListener('input', (e) => {
    if (e.target instanceof Element) {
      const s = dirtyFallback.get(e.target) ?? { interacted: false, blurred: false };
      s.interacted = true;
      dirtyFallback.set(e.target, s);
    }
    syncField(e.target, false);
  });

  document.addEventListener('change', (e) => syncField(e.target, true), true);

  document.addEventListener(
    'invalid',
    (e) => {
      if (e.target instanceof Element) {
        dirtyFallback.set(e.target, { interacted: true, blurred: true });
        announced.add(e.target);
      }
      syncField(e.target, false);
    },
    true
  );
}
