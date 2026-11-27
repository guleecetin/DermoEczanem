type Props = {
  page: number;
  totalPages: number;
  onChange: (page: number) => void; // Hangi sayfaya geçileceğini üst bileşene bildirir
};

export function Pagination({ page, totalPages, onChange }: Props) {
  if (totalPages <= 1) return null; // Tek sayfa varsa hiç gösterme

  return (
    <div className="mt-6 flex items-center justify-center gap-3 text-sm">
      <button
        disabled={page <= 1}
        onClick={() => onChange(page - 1)}
        className="rounded-md border border-slate-300 px-3 py-1.5 disabled:opacity-40"
      >
        ← Önceki
      </button>
      <span className="text-slate-600">
        {page} / {totalPages}
      </span>
      <button
        disabled={page >= totalPages}
        onClick={() => onChange(page + 1)}
        className="rounded-md border border-slate-300 px-3 py-1.5 disabled:opacity-40"
      >
        Sonraki →
      </button>
    </div>
  );
}