import { Toaster as Sonner } from 'sonner';
import { useTheme } from '@/hooks/useTheme';

/** Toast host. Call toast.success("Saved") or toast.error("Could not save") from 'sonner' anywhere. */
export function Toaster() {
  const { resolved } = useTheme();
  return <Sonner theme={resolved} position="top-center" closeButton richColors />;
}
