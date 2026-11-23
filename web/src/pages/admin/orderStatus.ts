// Backend'deki OrderStatus enum'unun Türkçe karşılıkları
export const orderStatusLabels: Record<string, string> = {
  PendingPayment: "Ödeme bekliyor",
  Paid: "Ödendi",
  Preparing: "Hazırlanıyor",
  Shipped: "Kargoda",
  Delivered: "Teslim edildi",
  Cancelled: "İptal",
  Refunded: "İade",
};

export const orderStatusColors: Record<string, string> = {
  PendingPayment: "bg-amber-100 text-amber-800",
  Paid: "bg-sky-100 text-sky-800",
  Preparing: "bg-indigo-100 text-indigo-800",
  Shipped: "bg-violet-100 text-violet-800",
  Delivered: "bg-emerald-100 text-emerald-800",
  Cancelled: "bg-slate-200 text-slate-600",
  Refunded: "bg-slate-200 text-slate-600",
};