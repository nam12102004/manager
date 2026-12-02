/**
 * Chèn thanh công cụ in tiện lợi và script tự động kích hoạt in vào nội dung HTML.
 * Thanh công cụ được ẩn khi in bằng CSS @media print.
 */
function preparePrintHtml(htmlContent) {
  const toolbarAndScript = `
  <style>
    @media print {
      .print-actions-toolbar,
      .print-actions-toolbar * {
        display: none !important;
      }
    }
    .print-actions-toolbar {
      position: fixed;
      top: 14px;
      right: 14px;
      display: flex;
      align-items: center;
      gap: 8px;
      z-index: 999999;
      background: rgba(255, 255, 255, 0.98);
      padding: 8px 12px;
      border-radius: 8px;
      box-shadow: 0 4px 16px rgba(0, 0, 0, 0.15);
      border: 1px solid #cbd5e1;
      font-family: system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;
    }
    .print-actions-toolbar button {
      padding: 7px 14px;
      border-radius: 6px;
      font-size: 13px;
      font-weight: 500;
      cursor: pointer;
      display: inline-flex;
      align-items: center;
      gap: 6px;
      border: 1px solid transparent;
      transition: all 0.15s ease;
    }
    .print-actions-toolbar .btn-print-now {
      background: #0284c7;
      color: #ffffff;
    }
    .print-actions-toolbar .btn-print-now:hover {
      background: #0369a1;
    }
    .print-actions-toolbar .btn-close-tab {
      background: #f1f5f9;
      color: #334155;
      border-color: #cbd5e1;
    }
    .print-actions-toolbar .btn-close-tab:hover {
      background: #e2e8f0;
    }
  </style>

  <div class="print-actions-toolbar no-print">
    <button class="btn-print-now" onclick="window.focus(); window.print();" title="Bấm để in lại nếu bạn vô tình đóng hộp thoại in">
      🖨️ In Phiếu (Ctrl + P)
    </button>
    <button class="btn-close-tab" onclick="window.close();" title="Đóng tab in này">
      ✕ Đóng tab
    </button>
  </div>

  <script>
    (function() {
      var triggered = false;
      function launchPrint() {
        if (triggered) return;
        triggered = true;
        setTimeout(function() {
          try {
            window.focus();
            window.print();
          } catch (e) {
            console.error('Print trigger error:', e);
          }
        }, 350);
      }

      if (document.readyState === 'complete' || document.readyState === 'interactive') {
        launchPrint();
      } else {
        window.addEventListener('DOMContentLoaded', launchPrint);
        window.addEventListener('load', launchPrint);
      }
    })();
  </script>
  `;

  if (htmlContent.includes('</body>')) {
    return htmlContent.replace('</body>', `${toolbarAndScript}</body>`);
  }
  return htmlContent + toolbarAndScript;
}

/**
 * Mở trang in ở tab trình duyệt mới một cách hoàn toàn ĐỘC LẬP (Decoupled Browsing Context).
 * Sử dụng Blob URL với rel="noopener noreferrer" để cắt đứt liên kết window.opener với trang gốc.
 * Điều này đảm bảo trang web cũ HOÀN TOÀN TƯƠNG TÁC ĐƯỢC BÌNH THƯỜNG (không bị đơ, không bị freeze giao diện)
 * ngay cả khi hộp thoại in đang mở ở tab mới.
 */
export function printInNewTab(htmlContent) {
  try {
    const fullHtml = preparePrintHtml(htmlContent);

    // Sử dụng Blob URL kết hợp liên kết rel="noopener noreferrer"
    // Cắt đứt quan hệ window.opener để Chromium không khóa (freeze) event loop của tab gốc
    const blob = new Blob([fullHtml], { type: 'text/html;charset=utf-8' });
    const blobUrl = URL.createObjectURL(blob);

    const link = document.createElement('a');
    link.href = blobUrl;
    link.target = '_blank';
    link.rel = 'noopener noreferrer';
    link.style.display = 'none';
    document.body.appendChild(link);
    link.click();

    // Thu hồi bộ nhớ và dọn dẹp sau 60 giây
    setTimeout(() => {
      try {
        if (link.parentNode) {
          link.parentNode.removeChild(link);
        }
        URL.revokeObjectURL(blobUrl);
      } catch {}
    }, 60000);

    return true;
  } catch (err) {
    console.error('Lỗi khi mở tab in tách biệt, chuyển sang fallback:', err);
    try {
      const fullHtml = preparePrintHtml(htmlContent);
      const printWindow = window.open('', '_blank');
      if (!printWindow) {
        alert('Vui lòng cho phép trình duyệt mở tab mới (Pop-up) để in hóa đơn.');
        return false;
      }
      try {
        printWindow.opener = null;
      } catch {}
      printWindow.document.open();
      printWindow.document.write(fullHtml);
      printWindow.document.close();
      return true;
    } catch (fallbackErr) {
      console.error('Fallback print error:', fallbackErr);
      return false;
    }
  }
}

/**
 * Tùy chọn In trực tiếp qua iframe ẩn trên trang hiện tại (không cần mở tab mới)
 */
export function printDirect(htmlContent) {
  try {
    let iframe = document.getElementById('__app_silent_print_frame__');
    if (!iframe) {
      iframe = document.createElement('iframe');
      iframe.id = '__app_silent_print_frame__';
      iframe.style.position = 'fixed';
      iframe.style.top = '-9999px';
      iframe.style.left = '-9999px';
      iframe.style.width = '1px';
      iframe.style.height = '1px';
      iframe.style.opacity = '0';
      iframe.style.border = 'none';
      iframe.style.pointerEvents = 'none';
      document.body.appendChild(iframe);
    }

    const doc = iframe.contentWindow || iframe.contentDocument;
    const iframeDoc = doc.document || doc;
    iframeDoc.open();
    iframeDoc.write(htmlContent);
    iframeDoc.close();

    setTimeout(() => {
      iframe.contentWindow.focus();
      iframe.contentWindow.print();
    }, 300);

    return true;
  } catch (err) {
    console.error('In trực tiếp thất bại, chuyển sang mở tab mới:', err);
    return printInNewTab(htmlContent);
  }
}

