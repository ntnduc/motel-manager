import { useEffect } from 'react'
import AppRoutes from '@/routes'
import { bootstrapAuth } from '@/lib/auth'

export default function App() {
  // Restore the session from the httpOnly refresh cookie on page load.
  useEffect(() => {
    void bootstrapAuth()
  }, [])
  return <AppRoutes />
}
