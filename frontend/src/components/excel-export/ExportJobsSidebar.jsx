import React from 'react';
import { Clock, Inbox, CheckCircle2, AlertCircle, Loader2, Download, X } from 'lucide-react';
import { formatBytes } from './excelExportConstants';

export default function ExportJobsSidebar({ jobs, downloadJob, updateJobFileName, dismissJob }) {
  return (
    <div className="xe-card">
      <div className="xe-jobs-head">
        <Clock size={16} color="var(--primary)" />
        File gần đây
        <span className="xe-jobs-count">{jobs.length}</span>
      </div>
      {jobs.length === 0 ? (
        <div className="xe-empty">
          <Inbox size={30} />
          Chưa có file nào trong phiên này
        </div>
      ) : (
        <div className="xe-jobs-list">
          {jobs.map((job) => {
            const done = job.status === 'completed';
            const failed = job.status === 'failed';
            const pct = Math.min(100, Math.max(0, job.progressPercentage || 0));
            const color = failed
              ? 'var(--danger)'
              : done
              ? 'var(--success)'
              : 'var(--primary)';
            const bg = failed
              ? 'var(--danger-light)'
              : done
              ? 'var(--success-light)'
              : 'var(--primary-light)';

            return (
              <div key={job.jobId} className="xe-job">
                <div className="xe-job-top">
                  <div className="xe-job-icon" style={{ background: bg, color }}>
                    {done ? (
                      <CheckCircle2 size={16} />
                    ) : failed ? (
                      <AlertCircle size={16} />
                    ) : (
                      <Loader2 size={16} className="animate-spin" />
                    )}
                  </div>
                  <div style={{ flex: 1, minWidth: 0 }}>
                    <div className="xe-job-title">{job.title}</div>
                    {done && (
                      <div style={{ display: 'flex', alignItems: 'center', gap: '6px', margin: '4px 0' }}>
                        <span style={{ fontSize: '0.72rem', color: 'var(--text-muted)', whiteSpace: 'nowrap' }}>Tên file:</span>
                        <input
                          type="text"
                          className="form-input"
                          value={job.customFileName || job.fileName || ''}
                          onChange={(e) => updateJobFileName(job.jobId, e.target.value)}
                          placeholder="Tên file tải về..."
                          style={{
                            fontSize: '0.75rem',
                            padding: '2px 6px',
                            height: '24px',
                            maxWidth: '240px',
                          }}
                          title="Bấm để sửa tên file trước khi tải về"
                        />
                      </div>
                    )}
                    <div className="xe-job-meta">
                      {done
                        ? [formatBytes(job.fileSize), 'Lưu trên máy chủ 2 giờ'].filter(Boolean).join(' · ')
                        : failed
                        ? job.message || 'Xuất thất bại'
                        : `${job.message || 'Đang xử lý'} · ${pct}%`}
                    </div>
                  </div>
                  {done ? (
                    <button
                      type="button"
                      className="btn btn-outline btn-sm"
                      onClick={() => downloadJob(job.jobId, job.fileName)}
                      title="Tải file"
                      aria-label="Tải file"
                    >
                      <Download size={14} />
                    </button>
                  ) : (
                    <button
                      type="button"
                      className="btn btn-ghost btn-sm"
                      onClick={() => dismissJob(job.jobId)}
                      title="Ẩn"
                      aria-label="Ẩn"
                    >
                      <X size={14} />
                    </button>
                  )}
                </div>
                {!done && !failed && (
                  <div className="xe-progress">
                    <div style={{ width: `${pct}%`, background: color }} />
                  </div>
                )}
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
