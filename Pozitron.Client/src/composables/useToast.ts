import { ref } from 'vue';

export type ToastType = 'info' | 'error' | 'success';

export interface ToastAction {
  label: string;
  onClick: () => void;
}

export interface ToastItem {
  id: number;
  message: string;
  type: ToastType;
  action?: ToastAction;
}

const toasts = ref<ToastItem[]>([]);
let nextId = 1;

export function useToast() {
  const removeToast = (id: number) => {
    toasts.value = toasts.value.filter(t => t.id !== id);
  };

  const showToast = (
    message: string,
    type: ToastType = 'info',
    duration = 3500,
    action?: ToastAction
  ) => {
    const id = nextId++;
    toasts.value.push({ id, message, type, action });
    if (duration > 0) {
      setTimeout(() => removeToast(id), duration);
    }
  };

  return {
    toasts,
    showToast,
    removeToast
  };
}
