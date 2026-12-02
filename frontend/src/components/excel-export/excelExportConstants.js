import { TrendingUp, ShoppingBag, Boxes, ArrowLeftRight, Wallet, FileText } from 'lucide-react';
export const PRESET_STORAGE_KEY = 'debtmanager_export_presets_v2';

export const BUILT_IN_PRESETS = [
  {
    id: 'preset-sales-employee-day',
    name: '🧑‍💼 Doanh số nhân viên theo ngày',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'sales',
    periodMode: 'month',
    granularity: 'day',
    groupBy: 'employee',
    partnerType: 'customer',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: false,
    includeDetailSheet: true,
  },
  {
    id: 'preset-sales-employee-product',
    name: '📦 Nhân viên & Sản phẩm theo tuần',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'sales',
    periodMode: 'month',
    granularity: 'week',
    groupBy: 'employee_product',
    partnerType: 'customer',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: true,
    includeDetailSheet: true,
  },
  {
    id: 'preset-sales-employee-partner',
    name: '🤝 Nhân viên & Khách hàng theo tháng',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'sales',
    periodMode: 'year',
    granularity: 'month',
    groupBy: 'employee_partner',
    partnerType: 'customer',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: false,
    includeDetailSheet: true,
  },
  {
    id: 'preset-sales-product-day',
    name: '📊 Doanh số sản phẩm theo ngày',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'sales',
    periodMode: 'month',
    granularity: 'day',
    groupBy: 'product',
    partnerType: 'customer',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: false,
    includeDetailSheet: true,
  },
  {
    id: 'preset-price-analysis',
    name: '💲 Bảng đơn giá xuất bán theo kỳ',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'sales',
    periodMode: 'month',
    granularity: 'week',
    groupBy: 'product',
    partnerType: 'customer',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: true,
    includeDetailSheet: true,
  },
  {
    id: 'preset-sales-customer-week',
    name: '📈 Xuất bán khách hàng theo tuần',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'sales',
    periodMode: 'monthRange',
    granularity: 'week',
    groupBy: 'partner_product',
    partnerType: 'customer',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: false,
    includeDetailSheet: true,
  },
  {
    id: 'preset-purchases-supplier',
    name: '📥 Nhập hàng nhà cung cấp',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'purchases',
    periodMode: 'month',
    granularity: 'day',
    groupBy: 'product',
    partnerType: 'supplier',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: false,
    includeDetailSheet: true,
  },
  {
    id: 'preset-purchase-price-analysis',
    name: '🏷️ Đơn giá nhập hàng theo sản phẩm',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'purchases',
    periodMode: 'month',
    granularity: 'week',
    groupBy: 'product',
    partnerType: 'supplier',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: true,
    includeDetailSheet: true,
  },
  {
    id: 'preset-inventory-current',
    name: '📊 Tồn kho hiện tại',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'inventory',
    periodMode: 'month',
    granularity: 'day',
    groupBy: 'product',
    partnerType: 'customer',
    includeQuantity: true,
    includeRevenue: true,
    includePrice: true,
    includeDetailSheet: true,
  },
  {
    id: 'preset-inout-product',
    name: '📦 Nhập - Xuất sản phẩm',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'inout',
    periodMode: 'month',
    granularity: 'week',
    groupBy: 'product',
    partnerType: 'customer',
    includeQuantity: true,
    includeRevenue: false,
    includePrice: false,
    includeDetailSheet: true,
  },
  {
    id: 'preset-cashflow-partner',
    name: '💳 Thu - Chi đối tác',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'cashflow',
    periodMode: 'month',
    granularity: 'month',
    groupBy: 'partner',
    partnerType: 'customer',
    includeQuantity: false,
    includeRevenue: true,
    includePrice: false,
    includeDetailSheet: true,
  },
  {
    id: 'preset-debt-period',
    name: '📑 Công nợ từ đầu (Lũy kế)',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'debt',
    debtMode: 'from_beginning',
    periodMode: 'month',
    granularity: 'month',
    groupBy: 'partner',
    partnerType: 'customer',
    includeQuantity: false,
    includeRevenue: true,
    includePrice: false,
    includeDetailSheet: true,
  },
  {
    id: 'preset-debt-in-period',
    name: '⚡ Công nợ phát sinh trong kỳ',
    isBuiltIn: true,
    tab: 'report',
    reportType: 'debt',
    debtMode: 'in_period',
    periodMode: 'month',
    granularity: 'month',
    groupBy: 'partner',
    partnerType: 'customer',
    includeQuantity: false,
    includeRevenue: true,
    includePrice: false,
    includeDetailSheet: true,
  },
];

export const REPORT_ACCENTS = {
  sales: { color: 'var(--primary)', bg: 'var(--primary-light)', glow: 'var(--primary-glow)' },
  purchases: { color: 'var(--warning)', bg: 'var(--warning-light)', glow: 'rgba(245, 158, 11, 0.2)' },
  inventory: { color: '#0d9488', bg: 'rgba(13, 148, 136, 0.12)', glow: 'rgba(13, 148, 136, 0.25)' },
  inout: { color: 'var(--purple)', bg: 'var(--purple-light)', glow: 'rgba(139, 92, 246, 0.2)' },
  cashflow: { color: 'var(--success)', bg: 'var(--success-light)', glow: 'rgba(16, 185, 129, 0.2)' },
  debt: { color: 'var(--info)', bg: 'var(--info-light)', glow: 'rgba(6, 182, 212, 0.2)' },
};

export const STYLES = `
.xe-mode-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; margin-bottom: 16px; }
.xe-mode-card { display: flex; align-items: center; gap: 12px; padding: 12px 18px; border-radius: var(--radius-lg); border: 1.5px solid var(--border-color); background: var(--bg-card); cursor: pointer; text-align: left; transition: all var(--transition-fast); color: var(--text-primary); font-family: inherit; }
.xe-mode-card:hover { border-color: var(--primary); box-shadow: var(--shadow-sm); }
.xe-mode-card.active { border-color: var(--primary); background: var(--primary-light); box-shadow: 0 0 0 3px var(--primary-glow); }
.xe-mode-icon { width: 36px; height: 36px; border-radius: var(--radius-md); display: flex; align-items: center; justify-content: center; flex-shrink: 0; background: var(--bg-tertiary); color: var(--text-muted); }
.xe-mode-card.active .xe-mode-icon { background: var(--primary); color: #fff; }
.xe-mode-title { font-weight: 700; font-size: 0.9375rem; }

/* Step 1: Report Cards */
.xe-report-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 10px; }
.xe-report-card { position: relative; display: flex; flex-direction: column; gap: 10px; padding: 12px 14px; border-radius: var(--radius-md); border: 1.5px solid var(--border-color); background: var(--bg-secondary); cursor: pointer; transition: all var(--transition-fast); text-align: left; color: var(--text-primary); font-family: inherit; }
.xe-report-card:hover { border-color: var(--text-muted); transform: translateY(-1px); box-shadow: var(--shadow-xs); }
.xe-report-card-top { display: flex; align-items: center; justify-content: space-between; }
.xe-report-card-icon { width: 32px; height: 32px; border-radius: var(--radius-sm); display: flex; align-items: center; justify-content: center; background: var(--bg-tertiary); color: var(--text-muted); transition: all var(--transition-fast); }
.xe-report-card-title { font-size: 0.875rem; font-weight: 700; }

/* Presets Bar */
.xe-presets { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; padding: 10px 14px; border-radius: var(--radius-lg); background: var(--bg-card); border: 1px solid var(--border-color); margin-bottom: 16px; }
.xe-presets-label { display: flex; align-items: center; gap: 6px; font-size: 0.76rem; font-weight: 700; color: var(--text-muted); text-transform: uppercase; letter-spacing: 0.04em; margin-right: 4px; }
.xe-chip { display: inline-flex; align-items: center; gap: 6px; padding: 5px 12px; border-radius: var(--radius-full); font-size: 0.8rem; font-weight: 600; border: 1px solid var(--border-color); background: var(--bg-tertiary); color: var(--text-secondary); cursor: pointer; transition: all var(--transition-fast); user-select: none; }
.xe-chip:hover { border-color: var(--primary); color: var(--primary); }
.xe-chip.active { background: var(--primary); border-color: var(--primary); color: #fff; }
.xe-chip.custom { border-style: dashed; }
.xe-chip-x { display: flex; background: transparent; border: none; color: inherit; opacity: 0.65; cursor: pointer; padding: 0; }
.xe-chip-x:hover { opacity: 1; }

/* Main 2-column layout */
.xe-layout { display: grid; grid-template-columns: minmax(0, 1fr) 350px; gap: 16px; align-items: start; }
@media (max-width: 1100px) { .xe-layout { grid-template-columns: 1fr; } }

.xe-card { background: var(--bg-card); border: 1px solid var(--border-color); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }
.xe-section { padding: 18px 20px; border-bottom: 1px solid var(--border-light); }
.xe-section:last-child { border-bottom: none; }
.xe-section-head { display: flex; align-items: center; gap: 10px; margin-bottom: 14px; }
.xe-step { width: 24px; height: 24px; border-radius: 50%; background: var(--primary-light); color: var(--primary); font-size: 0.75rem; font-weight: 800; display: flex; align-items: center; justify-content: center; flex-shrink: 0; }
.xe-section-title { font-weight: 700; font-size: 0.9375rem; color: var(--text-primary); }
.xe-section-hint { font-size: 0.76rem; color: var(--text-muted); margin-left: auto; }

.xe-field-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(250px, 1fr)); gap: 14px; }
.xe-label { display: flex; align-items: center; gap: 6px; font-size: 0.8rem; font-weight: 600; color: var(--text-secondary); margin-bottom: 7px; }

/* Step 2: Time & Granularity Grid */
.xe-time-grid { display: grid; grid-template-columns: 1.35fr 1fr; gap: 18px; align-items: start; }
@media (max-width: 820px) { .xe-time-grid { grid-template-columns: 1fr; } }

.xe-period-pills { display: grid; grid-template-columns: repeat(3, 1fr); gap: 6px; background: var(--bg-tertiary); padding: 5px; border-radius: var(--radius-md); border: 1px solid var(--border-color); }
@media (max-width: 560px) { .xe-period-pills { grid-template-columns: repeat(2, 1fr); } }
.xe-period-pill { border: none; background: transparent; padding: 7px 10px; border-radius: var(--radius-sm); font-size: 0.8rem; font-weight: 600; color: var(--text-secondary); cursor: pointer; font-family: inherit; transition: all var(--transition-fast); text-align: center; white-space: nowrap; }
.xe-period-pill:hover { color: var(--text-primary); background: rgba(255,255,255,0.4); }
.xe-period-pill.active { background: var(--bg-secondary); color: var(--primary); box-shadow: var(--shadow-xs); font-weight: 700; }

.xe-time-picker-box { margin-top: 10px; padding: 11px 13px; border-radius: var(--radius-md); background: var(--bg-primary); border: 1px solid var(--border-color); display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
.xe-nav-btn { width: 34px; height: 34px; border-radius: var(--radius-sm); border: 1px solid var(--border-color); background: var(--bg-secondary); color: var(--text-secondary); display: inline-flex; align-items: center; justify-content: center; cursor: pointer; transition: all var(--transition-fast); flex-shrink: 0; }
.xe-nav-btn:hover { border-color: var(--primary); color: var(--primary); }
.xe-quick-btn { padding: 5px 10px; height: 34px; border-radius: var(--radius-sm); border: 1px solid var(--border-color); background: var(--bg-secondary); color: var(--text-secondary); font-size: 0.76rem; font-weight: 600; cursor: pointer; font-family: inherit; transition: all var(--transition-fast); }
.xe-quick-btn:hover { border-color: var(--primary); color: var(--primary); background: var(--primary-light); }

/* Granularity Cards */
.xe-gran-list { display: grid; grid-template-columns: repeat(3, 1fr); gap: 8px; }
.xe-gran-card { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 4px; padding: 11px 8px; border-radius: var(--radius-md); border: 1.5px solid var(--border-color); background: var(--bg-secondary); cursor: pointer; font-family: inherit; transition: all var(--transition-fast); text-align: center; }
.xe-gran-card:hover:not(:disabled) { border-color: var(--primary); }
.xe-gran-card.active { border-color: var(--primary); background: var(--primary-light); color: var(--primary); box-shadow: 0 0 0 2px var(--primary-glow); }
.xe-gran-card:disabled { opacity: 0.4; cursor: not-allowed; background: var(--bg-tertiary); }
.xe-gran-title { font-size: 0.83rem; font-weight: 700; color: var(--text-primary); }
.xe-gran-card.active .xe-gran-title { color: var(--primary); }
.xe-gran-badge { font-size: 0.7rem; font-weight: 600; padding: 1px 7px; border-radius: var(--radius-full); background: var(--bg-tertiary); color: var(--text-muted); }
.xe-gran-card.active .xe-gran-badge { background: var(--primary); color: #ffffff; }

/* Partner Switcher Pills */
.xe-partner-tabs { display: inline-flex; gap: 6px; padding: 4px; background: var(--bg-tertiary); border-radius: var(--radius-md); border: 1px solid var(--border-color); margin-bottom: 12px; }
.xe-partner-tab { display: inline-flex; align-items: center; gap: 7px; padding: 7px 16px; border-radius: var(--radius-sm); border: none; background: transparent; color: var(--text-secondary); font-size: 0.82rem; font-weight: 600; cursor: pointer; font-family: inherit; transition: all var(--transition-fast); }
.xe-partner-tab:hover { color: var(--text-primary); }
.xe-partner-tab.active { background: var(--bg-secondary); color: var(--primary); box-shadow: var(--shadow-xs); font-weight: 700; }

/* Warehouse Quick Chips */
.xe-wh-chips { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
.xe-wh-chip { display: inline-flex; align-items: center; gap: 6px; padding: 6px 13px; border-radius: var(--radius-md); border: 1.5px solid var(--border-color); background: var(--bg-secondary); color: var(--text-secondary); font-size: 0.81rem; font-weight: 600; cursor: pointer; font-family: inherit; transition: all var(--transition-fast); user-select: none; }
.xe-wh-chip:hover { border-color: var(--primary); color: var(--text-primary); }
.xe-wh-chip.active { border-color: var(--primary); background: var(--primary-light); color: var(--primary); }

/* Step 4: Group By Cards */
.xe-group-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 8px; }
.xe-group-card { position: relative; display: flex; align-items: center; gap: 10px; padding: 10px 13px; border-radius: var(--radius-md); border: 1.5px solid var(--border-color); background: var(--bg-secondary); cursor: pointer; font-family: inherit; transition: all var(--transition-fast); text-align: left; color: var(--text-secondary); }
.xe-group-card:hover { border-color: var(--primary); color: var(--text-primary); }
.xe-group-card.active { border-color: var(--primary); background: var(--primary-light); color: var(--primary); font-weight: 700; }
.xe-group-radio { width: 16px; height: 16px; border-radius: 50%; border: 1.5px solid var(--border-color); display: flex; align-items: center; justify-content: center; flex-shrink: 0; background: var(--bg-secondary); }
.xe-group-card.active .xe-group-radio { border-color: var(--primary); background: var(--primary); color: #ffffff; }
.xe-group-text { font-size: 0.82rem; font-weight: 600; line-height: 1.3; }

/* Metric Toggles */
.xe-toggle-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(165px, 1fr)); gap: 10px; }
.xe-toggle { position: relative; display: flex; align-items: center; gap: 10px; padding: 11px 14px; border-radius: var(--radius-md); border: 1.5px solid var(--border-color); background: var(--bg-secondary); cursor: pointer; transition: all var(--transition-fast); text-align: left; font-family: inherit; color: var(--text-primary); }
.xe-toggle:hover { border-color: var(--primary); }
.xe-toggle.on { border-color: var(--primary); background: var(--primary-light); }
.xe-toggle-icon { width: 32px; height: 32px; border-radius: var(--radius-sm); display: flex; align-items: center; justify-content: center; background: var(--bg-tertiary); color: var(--text-muted); flex-shrink: 0; }
.xe-toggle.on .xe-toggle-icon { background: var(--primary); color: #fff; }
.xe-toggle-title { font-size: 0.84rem; font-weight: 700; }
.xe-check { position: absolute; top: 8px; right: 8px; width: 18px; height: 18px; border-radius: 50%; border: 1.5px solid var(--border-color); display: flex; align-items: center; justify-content: center; background: var(--bg-secondary); }
.xe-toggle.on .xe-check { background: var(--primary); border-color: var(--primary); color: #fff; }

.xe-switch-row { display: inline-flex; align-items: center; gap: 10px; margin-top: 14px; font-size: 0.83rem; font-weight: 600; color: var(--text-secondary); cursor: pointer; user-select: none; }
.xe-switch { width: 36px; height: 20px; border-radius: 999px; background: var(--border-color); position: relative; transition: background var(--transition-fast); flex-shrink: 0; }
.xe-switch::after { content: ''; position: absolute; top: 2px; left: 2px; width: 16px; height: 16px; border-radius: 50%; background: #fff; box-shadow: var(--shadow-xs); transition: left var(--transition-fast); }
.xe-switch.on { background: var(--primary); }
.xe-switch.on::after { left: 18px; }

.xe-warning-box { display: flex; align-items: center; gap: 8px; padding: 10px 14px; border-radius: var(--radius-md); background: var(--warning-light); color: var(--warning-text); font-size: 0.8rem; font-weight: 600; margin-top: 12px; border: 1px solid rgba(245, 158, 11, 0.35); }

/* Right Summary & Queue */
.xe-side { position: sticky; top: 16px; display: flex; flex-direction: column; gap: 16px; }
.xe-summary-head { padding: 15px 18px; border-bottom: 1px solid var(--border-light); display: flex; align-items: center; gap: 8px; font-weight: 700; font-size: 0.9375rem; }
.xe-summary-list { padding: 8px 18px; }
.xe-summary-row { display: flex; justify-content: space-between; gap: 12px; padding: 8px 0; font-size: 0.82rem; border-bottom: 1px dashed var(--border-light); }
.xe-summary-row:last-child { border-bottom: none; }
.xe-summary-row span:first-child { color: var(--text-muted); }
.xe-summary-row span:last-child { font-weight: 600; color: var(--text-primary); text-align: right; }
.xe-summary-foot { padding: 14px 18px 18px; display: flex; flex-direction: column; gap: 10px; }
.xe-export-btn { width: 100%; justify-content: center; padding: 12px 16px; font-size: 0.9375rem; font-weight: 700; gap: 8px; }
.xe-save-row { display: flex; gap: 6px; }
.xe-save-row .form-input { flex: 1; font-size: 0.8rem; padding: 6px 10px; }

.xe-jobs-head { padding: 14px 18px; border-bottom: 1px solid var(--border-light); display: flex; align-items: center; gap: 8px; font-weight: 700; font-size: 0.9rem; }
.xe-jobs-count { margin-left: auto; font-size: 0.72rem; font-weight: 700; padding: 2px 8px; border-radius: 999px; background: var(--bg-tertiary); color: var(--text-muted); }
.xe-jobs-list { max-height: 380px; overflow-y: auto; }
.xe-job { padding: 12px 18px; border-bottom: 1px solid var(--border-light); display: flex; flex-direction: column; gap: 8px; }
.xe-job:last-child { border-bottom: none; }
.xe-job-top { display: flex; gap: 10px; align-items: flex-start; }
.xe-job-icon { width: 30px; height: 30px; border-radius: var(--radius-sm); display: flex; align-items: center; justify-content: center; flex-shrink: 0; }
.xe-job-title { font-size: 0.8rem; font-weight: 600; color: var(--text-primary); line-height: 1.35; flex: 1; word-break: break-word; }
.xe-job-meta { font-size: 0.72rem; color: var(--text-muted); margin-top: 2px; }
.xe-progress { height: 5px; border-radius: 999px; background: var(--bg-tertiary); overflow: hidden; }
.xe-progress > div { height: 100%; border-radius: 999px; transition: width 0.4s ease; }
.xe-empty { padding: 28px 18px; text-align: center; color: var(--text-muted); font-size: 0.82rem; }
.xe-empty svg { margin: 0 auto 8px; opacity: 0.5; display: block; }

.xe-group-card.disabled, .xe-group-card:disabled { opacity: 0.45; cursor: not-allowed; border-color: var(--border-color) !important; background: var(--bg-tertiary) !important; }
.xe-group-card.disabled:hover { border-color: var(--border-color) !important; color: var(--text-secondary) !important; }
.xe-toggle.disabled, .xe-toggle:disabled { opacity: 0.45; cursor: not-allowed; border-color: var(--border-color) !important; background: var(--bg-tertiary) !important; }
.xe-toggle.disabled:hover { border-color: var(--border-color) !important; }
`;

export const formatBytes = (bytes) => {
  if (!bytes) return '';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(1)) + ' ' + sizes[i];
};

export const REPORT_ICONS = {
  sales: TrendingUp,
  purchases: ShoppingBag,
  inventory: Boxes,
  inout: ArrowLeftRight,
  cashflow: Wallet,
  debt: FileText,
};

