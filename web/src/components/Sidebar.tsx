import { NavLink } from 'react-router-dom'
import {
  BarChart3,
  Building2,
  DoorOpen,
  FileText,
  Home,
  Receipt,
  UserCircle,
  Users,
  type LucideIcon,
} from 'lucide-react'
import { cn } from '@/lib/utils'

interface NavItem {
  to: string
  label: string
  icon: LucideIcon
  end?: boolean
}

export const navItems: NavItem[] = [
  { to: '/', label: 'Trang chủ', icon: Home, end: true },
  { to: '/properties', label: 'Tài sản', icon: Building2 },
  { to: '/rooms', label: 'Phòng', icon: DoorOpen },
  { to: '/contracts', label: 'Hợp đồng', icon: FileText },
  { to: '/invoices', label: 'Hóa đơn', icon: Receipt },
  { to: '/clients', label: 'Khách thuê', icon: Users },
  { to: '/reports', label: 'Báo cáo', icon: BarChart3 },
  { to: '/profile', label: 'Hồ sơ', icon: UserCircle },
]

export default function Sidebar({ onNavigate }: { onNavigate?: () => void }) {
  return (
    <nav className="flex flex-col gap-1 p-3">
      {navItems.map(({ to, label, icon: Icon, end }) => (
        <NavLink
          key={to}
          to={to}
          end={end}
          onClick={onNavigate}
          className={({ isActive }) =>
            cn(
              'flex items-center gap-3 rounded-md px-3 py-2 text-sm font-medium transition-colors',
              isActive
                ? 'bg-primary text-primary-foreground'
                : 'text-muted-foreground hover:bg-accent hover:text-accent-foreground',
            )
          }
        >
          <Icon className="h-4 w-4" />
          {label}
        </NavLink>
      ))}
    </nav>
  )
}
