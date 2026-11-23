// Backend DTO'larının TypeScript karşılıkları. Hepsi tek yerde.
export type Product = {
  id: string;
  name: string;
  slug: string;
  brandName: string;
  categoryName: string;
  retailPrice: number;
  dealerPrice: number | null; // Sadece onaylı bayiye (ve admin'e) dolu gelir
  minDealerQuantity: number | null;
  inStock: boolean;
  imageUrl: string | null;
};

// Admin listesinde aynı DTO, ama stok ve bayi alanları dolu gelir
export type AdminProduct = Product & {
  dealerPrice: number;
  minDealerQuantity: number;
  stock: number;
  isActive: boolean;
};

export type PagedResult<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
};

export type ProductDetail = {
  id: string;
  name: string;
  slug: string;
  description: string;
  type: string;
  regulatoryNumber: string | null;
  retailPrice: number;
  dealerPrice: number | null;
  minDealerQuantity: number | null;
  inStock: boolean;
  tags: string[];
  brandName: string;
  categoryName: string;
  images: string[];
  legalNotice: string | null;
};

export type CartLine = {
  productId: string;
  name: string;
  slug: string;
  imageUrl: string | null;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
  available: boolean;
  problem: string | null;
};

export type CartQuote = {
  lines: CartLine[];
  subTotal: number;
  shippingCost: number;
  total: number;
  canCheckout: boolean;
};

export type OrderItem = {
  productId: string;
  productName: string;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
};

export type OrderDto = {
  orderNumber: string;
  status: string;
  items: OrderItem[];
  subTotal: number;
  shippingCost: number;
  total: number;
  shippingFullName: string;
  shippingAddress: string;
  shippingCity: string;
  createdAt: string;
};