import { createContext, useContext, useEffect, useState, type ReactNode } from "react";

// Sepette sadece ürün ID'si ve adet tutuyoruz. FİYAT YOK: fiyatı her zaman backend hesaplayacak.
export type CartItem = { productId: string; quantity: number };

type CartContextValue = {
  items: CartItem[];
  count: number;
  add: (productId: string) => void;
  setQuantity: (productId: string, quantity: number) => void;
  remove: (productId: string) => void;
  clear: () => void;
};

const CartContext = createContext<CartContextValue | null>(null);

// Sayfa yenilenince sepet kaybolmasın: tarayıcının hafızasına (localStorage) yazıyoruz.
function loadCart(): CartItem[] {
  try {
    const saved = localStorage.getItem("cart");
    return saved ? JSON.parse(saved) : [];
  } catch {
    return [];
  }
}

export function CartProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<CartItem[]>(loadCart);

  // items her değiştiğinde localStorage'a kaydet
  useEffect(() => {
    try {
      localStorage.setItem("cart", JSON.stringify(items));
    } catch {
      // Tarayıcı depolamayı kapattıysa sepet sadece bellekte kalır
    }
  }, [items]);

  const add = (productId: string) =>
    setItems((prev) => {
      const existing = prev.find((i) => i.productId === productId);
      return existing
        ? prev.map((i) => (i.productId === productId ? { ...i, quantity: i.quantity + 1 } : i))
        : [...prev, { productId, quantity: 1 }];
    });

  const setQuantity = (productId: string, quantity: number) =>
    setItems((prev) =>
      quantity <= 0
        ? prev.filter((i) => i.productId !== productId)
        : prev.map((i) => (i.productId === productId ? { ...i, quantity } : i)),
    );

  const remove = (productId: string) => setItems((prev) => prev.filter((i) => i.productId !== productId));
  const clear = () => setItems([]);

  const count = items.reduce((sum, i) => sum + i.quantity, 0);

  return (
    <CartContext.Provider value={{ items, count, add, setQuantity, remove, clear }}>
      {children}
    </CartContext.Provider>
  );
}

// Component'ler sepete bununla ulaşıyor: const { count, add } = useCart();
export function useCart() {
  const context = useContext(CartContext);
  if (!context) throw new Error("useCart, CartProvider içinde kullanılmalı.");
  return context;
}