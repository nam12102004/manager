import React from 'react';
import { Check } from 'lucide-react';

export function ToggleCard({ on, onClick, icon: Icon, title, disabled = false, disabledTooltip = '' }) {
  return (
    <button
      type="button"
      className={`xe-toggle ${on && !disabled ? 'on' : ''} ${disabled ? 'disabled' : ''}`}
      onClick={disabled ? undefined : onClick}
      aria-pressed={on && !disabled}
      disabled={disabled}
      title={disabled ? disabledTooltip : undefined}
    >
      <div className="xe-toggle-icon"><Icon size={16} /></div>
      <div style={{ display: 'flex', flexDirection: 'column', gap: 2, flex: 1, minWidth: 0, textAlign: 'left' }}>
        <div className="xe-toggle-title">{title}</div>
        {disabled && disabledTooltip && (
          <span style={{ fontSize: '0.68rem', color: 'var(--text-muted)', fontWeight: 500, lineHeight: 1.2 }}>
            {disabledTooltip}
          </span>
        )}
      </div>
      <span className="xe-check">{on && !disabled && <Check size={11} strokeWidth={3} />}</span>
    </button>
  );
}

export function Switch({ on, onChange, label }) {
  return (
    <label className="xe-switch-row" onClick={(e) => { e.preventDefault(); onChange(!on); }}>
      <span className={`xe-switch ${on ? 'on' : ''}`} />
      <span>{label}</span>
    </label>
  );
}
