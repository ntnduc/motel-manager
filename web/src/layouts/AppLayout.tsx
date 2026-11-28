import { useState } from 'react'
import { Outlet, useNavigate } from 'react-router-dom'
import { LogOut, Menu } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Sheet, SheetContent, SheetDescription, SheetTitle } from '@/components/ui/sheet'
import Sidebar from '@/components/Sidebar'
import PropertySelector from '@/components/PropertySelector'
import { PropertyProvider } from '@/context/PropertyContext'
import { useAuth } from '@/lib/auth'

export default function AppLayout() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [drawerOpen, setDrawerOpen] = useState(false)

  const handleLogout = async () => {
    await logout()
    navigate('/login', { replace: true })
  }

  return (
    <PropertyProvider>
      <div className="min-h-screen bg-background">
        <aside className="fixed inset-y-0 left-0 z-30 hidden w-60 border-r bg-card lg:block">
          <div className="flex h-14 items-center border-b px-5 text-lg font-bold">Home Tour</div>
          <Sidebar />
        </aside>

        <Sheet open={drawerOpen} onOpenChange={setDrawerOpen}>
          <SheetContent side="left" className="w-64 p-0 lg:hidden">
            <SheetTitle className="flex h-14 items-center border-b px-5 text-lg font-bold">Home Tour</SheetTitle>
            <SheetDescription className="sr-only">Menu điều hướng</SheetDescription>
            <Sidebar onNavigate={() => setDrawerOpen(false)} />
          </SheetContent>
        </Sheet>

        <div className="lg:pl-60">
          <header className="sticky top-0 z-20 flex h-14 items-center gap-3 border-b bg-background px-4">
            <Button
              variant="ghost"
              size="icon"
              className="lg:hidden"
              aria-label="Mở menu"
              onClick={() => setDrawerOpen(true)}
            >
              <Menu className="h-5 w-5" />
            </Button>
            <PropertySelector />
            <div className="ml-auto flex items-center gap-3">
              <span className="hidden max-w-[160px] truncate text-sm font-medium sm:inline">
                {user?.fullName}
              </span>
              <Button variant="outline" size="sm" onClick={handleLogout}>
                <LogOut className="h-4 w-4" />
                <span className="hidden sm:inline">Đăng xuất</span>
              </Button>
            </div>
          </header>
          <main className="p-4 md:p-6">
            <Outlet />
          </main>
        </div>
      </div>
    </PropertyProvider>
  )
}
