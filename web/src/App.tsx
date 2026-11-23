import { BrowserRouter, Routes, Route } from "react-router";
import { AuthProvider } from "./auth/AuthContext";
import { AdminRoute } from "./auth/AdminRoute";
import { CartProvider } from "./cart/CartContext";
import { Header } from "./components/Header";
import { HomePage } from "./pages/HomePage";
import { ProductPage } from "./pages/ProductPage";
import { CartPage } from "./pages/CartPage";
import { LoginPage } from "./pages/LoginPage";
import { CheckoutPage } from "./pages/CheckoutPage";
import { OrderPage } from "./pages/OrderPage";
import { AdminLayout } from "./pages/admin/AdminLayout";
import { AdminHomePage } from "./pages/admin/AdminHomePage";
import { AdminProductsPage } from "./pages/admin/AdminProductsPage";
import { AdminProductFormPage } from "./pages/admin/AdminProductFormPage";
import { AdminDealersPage } from "./pages/admin/AdminDealersPage";
import { AdminOrdersPage } from "./pages/admin/AdminOrdersPage";
import { AdminOrderDetailPage } from "./pages/admin/AdminOrderDetailPage";
import { RegisterPage } from "./pages/RegisterPage";
import { MyOrdersPage } from "./pages/MyOrdersPage";
import { DealerApplyPage } from "./pages/DealerApplyPage";

function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <CartProvider>
          <Header />
          <main className="min-h-screen bg-slate-50 px-4 py-8">
            <div className="mx-auto max-w-6xl">
              <Routes>
                <Route path="/" element={<HomePage />} />
                <Route path="/urun/:slug" element={<ProductPage />} />
                <Route path="/sepet" element={<CartPage />} />
                <Route path="/giris" element={<LoginPage />} />
                                <Route path="/kayit" element={<RegisterPage />} />
                                                <Route path="/siparislerim" element={<MyOrdersPage />} />
                                                                <Route path="/bayi-basvuru" element={<DealerApplyPage />} />
                <Route path="/odeme" element={<CheckoutPage />} />
                <Route path="/siparis/:orderNumber" element={<OrderPage />} />

                <Route
                  path="/admin"
                  element={
                    <AdminRoute>
                      <AdminLayout />
                    </AdminRoute>
                  }
                >
                  <Route index element={<AdminHomePage />} />
                  <Route path="urunler" element={<AdminProductsPage />} />
                  <Route path="urunler/yeni" element={<AdminProductFormPage />} />
                  <Route path="urunler/:id" element={<AdminProductFormPage />} />
                  <Route path="bayiler" element={<AdminDealersPage />} />
                  <Route path="siparisler" element={<AdminOrdersPage />} />
                  <Route path="siparisler/:orderNumber" element={<AdminOrderDetailPage />} />
                </Route>
              </Routes>
            </div>
          </main>
        </CartProvider>
      </AuthProvider>
    </BrowserRouter>
  );
}

export default App;