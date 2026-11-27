import { useEffect, useState } from "react";

// value her değiştiğinde zamanlayıcıyı baştan kurar.
// delay ms boyunca yeni değişiklik gelmezse, debounced değeri günceller.
export function useDebounce<T>(value: T, delay = 400): T {
  const [debounced, setDebounced] = useState(value);

  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delay);
    // Cleanup: value delay dolmadan tekrar değişirse eski zamanlayıcı iptal edilir.
    // Debounce'un bütün sırrı bu satır.
    return () => clearTimeout(timer);
  }, [value, delay]);

  return debounced;
}