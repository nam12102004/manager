import React, { useState, Suspense, lazy } from 'react';
import { AuthProvider, useAuth } from './context/AuthContext';
import { ThemeProvider } from './context/ThemeContext';
import { NotificationProvider } from './context/NotificationContext';
import { ExportProvider } from './context/ExportContext';
import Layout from './components/layout/Layout';
import FloatingExportWidget from './components/common/FloatingExportWidget';
import ExportMatrixModal from './components/common/ExportMatrixModal';

// Pages
import Login from './pages/Login';

const Dashboard = lazy(() => import('./pages/Dashboard'));
const ProductCatalog = lazy(() => import('./pages/ProductCatalog'));
const Products = lazy(() => import('./pages/Products'));
const Exports = lazy(() => import('./pages/Exports'));
const Imports = lazy(() => import('./pages/Imports'));
const Customers = lazy(() => import('./pages/Customers'));
const Suppliers = lazy(() => import('./pages/Suppliers'));
const Employees = lazy(() => import('./pages/Employees'));
const CashBook = lazy(() => import('./pages/CashBook'));
const Reports = lazy(() => import('./pages/Reports'));
const ExcelExport = lazy(() => import('./pages/ExcelExport'));
const Settings = lazy(() => import('./pages/Settings'));
const AuditHistory = lazy(() => import('./pages/AuditHistory'));
const Users = lazy(() => import('./pages/Users'));

const VALID_BASE_TABS = [
  'dashboard',
  'product-catalog',
  'products',
  'exports',
  'imports',
  'customers',
  'suppliers',
  'employees',
  'cashbook',
  'reports',
  'excel-export',
  'history',
  'users',
  'settings',
];

const isValidTab = (tab) => {
  if (!tab) return false;
  const base = tab.split(':')[0];
  return VALID_BASE_TABS.includes(base);
};

const getInitialTab = () => {
  const hash = window.location.hash.replace(/^#\/?/, '').trim();
  if (isValidTab(hash)) {
    return hash;
  }
  return 'dashboard';
};

function AppContent() {
  const { user, isAuthenticated, loading } = useAuth();
  const [activeTab, setActiveTabState] = useState(getInitialTab);

  const isAdmin = user?.role?.toLowerCase() === 'admin';

  const setActiveTab = React.useCallback(
    (tab) => {
      // Role Guard: non-admin cannot access history or users
      if (!isAdmin && (tab === 'history' || tab === 'users')) {
        tab = 'dashboard';
      }

      if (isValidTab(tab)) {
        setActiveTabState(tab);
        if (window.location.hash.replace(/^#\/?/, '').trim() !== tab) {
          window.location.hash = tab;
        }
      }
    },
    [isAdmin]
  );

  React.useEffect(() => {
    // If user is not admin and activeTab is a protected route, fallback to dashboard
    if (!isAdmin && (activeTab === 'history' || activeTab === 'users')) {
      setActiveTab('dashboard');
      return;
    }

    // Keep URL hash synchronized on initial mount
    const currentHash = window.location.hash.replace(/^#\/?/, '').trim();
    if (currentHash !== activeTab) {
      window.location.hash = activeTab;
    }

    const handleHashChange = () => {
      let newHash = window.location.hash.replace(/^#\/?/, '').trim();
      if (!isAdmin && (newHash === 'history' || newHash === 'users')) {
        newHash = 'dashboard';
      }
      if (isValidTab(newHash)) {
        setActiveTabState(newHash);
      }
    };

    window.addEventListener('hashchange', handleHashChange);
    return () => window.removeEventListener('hashchange', handleHashChange);
  }, [activeTab, isAdmin, setActiveTab]);

  if (loading) {
    return (
      <div
        style={{
          minHeight: '100vh',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          background: 'var(--bg-primary)',
          color: 'var(--text-muted)',
          fontSize: '1rem',
          fontWeight: 600,
        }}
      >
        Đang khởi động hệ thống DebtManager...
      </div>
    );
  }

  if (!isAuthenticated) {
    return <Login />;
  }


  const isProductsTab = activeTab === 'products' || activeTab.startsWith('products:');
  const selectedWarehouse = activeTab.includes(':') ? activeTab.split(':')[1] : 'overview';

  const getPageMeta = () => {
    if (isProductsTab) {
      if (selectedWarehouse === 'overview') {
        return {
          title: 'Tổng Quan Kho & Danh Mục Sản Phẩm',
          subtitle: 'Xem toàn bộ tồn kho các kho, thêm kho mới và đổi tên kho',
        };
      }
      return {
        title: 'Chi Tiết Tồn Kho & Sản Phẩm',
        subtitle: 'Quản lý, thêm và điều chỉnh tồn kho cho kho đã chọn',
      };
    }

    switch (activeTab) {
      case 'dashboard':
        return {
          title: 'Tổng Quan Hoạt Động',
          subtitle: 'Trung tâm chỉ huy bán hàng, kho đa điểm và công nợ',
        };
      case 'product-catalog':
        return {
          title: 'Danh Mục Sản Phẩm',
          subtitle: 'Quản lý thông tin hàng hóa, giá bán và xem sổ chi tiết giao dịch',
        };
      case 'exports':
        return {
          title: 'Phiếu Xuất',
          subtitle: 'Lập hóa đơn xuất hàng, trừ kho và tính nợ khách',
        };
      case 'imports':
        return {
          title: 'Phiếu Nhập',
          subtitle: 'Nhập hàng từ nhà cung cấp, tăng tồn kho và tính nợ NCC',
        };
      case 'customers':
        return {
          title: 'Khách Hàng & Sổ Nợ',
          subtitle: 'Theo dõi lịch sử mua nợ và thu tiền khách hàng',
        };
      case 'suppliers':
        return {
          title: 'Nhà Cung Cấp & Sổ Nợ',
          subtitle: 'Quản lý thông tin nhà cung ứng và công nợ phải chi',
        };
      case 'employees':
        return {
          title: 'Quản Lý Nhân Viên',
          subtitle: 'Tạo, xóa nhân viên và xem danh sách phiếu xuất hàng, tổng giá trị theo thời gian',
        };
      case 'cashbook':
        return {
          title: 'Thu - Chi Tiền Mặt',
          subtitle: 'Quản lý dòng tiền vào/ra và tồn quỹ ròng',
        };
      case 'reports':
        return {
          title: 'Báo Cáo Thống Kê Định Kỳ',
          subtitle: 'Báo cáo xuất nhập tồn và tổng hợp công nợ theo tháng',
        };
      case 'excel-export':
        return {
          title: 'Xuất Dữ Liệu Excel (Chạy Ngầm)',
          subtitle: 'Kết xuất ma trận xuất hàng ngày (1..31) doanh số & số lượng không nghẽn máy',
        };
      case 'settings':
        return {
          title: 'Cài Đặt Cửa Hàng & VietQR',
          subtitle: 'Cấu hình thông tin in hóa đơn và thanh toán ngân hàng',
        };
      case 'history':
        return {
          title: 'Lịch Sử Chỉnh Sửa & Đăng Nhập',
          subtitle: 'Nhật ký kiểm toán hoạt động hệ thống và lịch sử truy cập tài khoản',
        };
      case 'users':
        return {
          title: 'Quản Lý Tài Khoản & Phân Quyền',
          subtitle: 'Quản lý người dùng, tạo tài khoản nhân viên và đổi mật khẩu',
        };
      default:
        return { title: 'DebtManager', subtitle: '' };
    }
  };

  const meta = getPageMeta();

  return (
    <Layout
      activeTab={activeTab}
      onTabChange={setActiveTab}
      pageTitle={meta.title}
      pageSubtitle={meta.subtitle}
    >
      <Suspense fallback={<div style={{ padding: '2rem', textAlign: 'center', color: 'var(--text-muted)' }}>Đang tải trang...</div>}>
        {activeTab === 'dashboard' && (
          <Dashboard
            onNavigate={setActiveTab}
          />
        )}
        {activeTab === 'product-catalog' && (
          <ProductCatalog />
        )}
        {isProductsTab && (
          <Products
            initialWarehouse={selectedWarehouse}
            onWarehouseChange={(whId) => setActiveTab(`products:${whId}`)}
          />
        )}
        {activeTab === 'exports' && <Exports />}
        {activeTab === 'imports' && <Imports />}
        {activeTab === 'customers' && <Customers />}
        {activeTab === 'suppliers' && <Suppliers />}
        {activeTab === 'employees' && <Employees />}
        {activeTab === 'cashbook' && <CashBook />}
        {activeTab === 'reports' && <Reports />}
        {activeTab === 'excel-export' && <ExcelExport />}
        {activeTab === 'history' && (isAdmin ? <AuditHistory /> : <Dashboard />)}
        {activeTab === 'users' && (isAdmin ? <Users /> : <Dashboard />)}
        {activeTab === 'settings' && <Settings />}
      </Suspense>
      <ExportMatrixModal />
      <FloatingExportWidget />
    </Layout>
  );
}

export default function App() {
  return (
    <ThemeProvider>
      <NotificationProvider>
        <AuthProvider>
          <ExportProvider>
            <AppContent />
          </ExportProvider>
        </AuthProvider>
      </NotificationProvider>
    </ThemeProvider>
  );
}
