import { lazy, Suspense } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import AppLayout from '@/layouts/AppLayout'
import RequireAuth from '@/components/RequireAuth'

const LoginPage = lazy(() => import('@/pages/auth/LoginPage'))
const RegisterPage = lazy(() => import('@/pages/auth/RegisterPage'))
const DashboardPage = lazy(() => import('@/pages/dashboard/DashboardPage'))
const PropertyListPage = lazy(() => import('@/pages/properties/PropertyListPage'))
const PropertyFormPage = lazy(() => import('@/pages/properties/PropertyFormPage'))
const PropertyDetailPage = lazy(() => import('@/pages/properties/PropertyDetailPage'))
const RoomGridPage = lazy(() => import('@/pages/rooms/RoomGridPage'))
const ContractListPage = lazy(() => import('@/pages/contracts/ContractListPage'))
const ContractCreatePage = lazy(() => import('@/pages/contracts/ContractCreatePage'))
const ContractDetailPage = lazy(() => import('@/pages/contracts/ContractDetailPage'))
const InvoiceListPage = lazy(() => import('@/pages/invoices/InvoiceListPage'))
const InvoiceCreatePage = lazy(() => import('@/pages/invoices/InvoiceCreatePage'))
const InvoiceDetailPage = lazy(() => import('@/pages/invoices/InvoiceDetailPage'))
const ClientListPage = lazy(() => import('@/pages/clients/ClientListPage'))
const ReportsPage = lazy(() => import('@/pages/reports/ReportsPage'))
const ProfilePage = lazy(() => import('@/pages/profile/ProfilePage'))

function Loading() {
  return <div className="p-6 text-sm text-muted-foreground">Đang tải...</div>
}

export default function AppRoutes() {
  return (
    <Suspense fallback={<Loading />}>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />
        <Route element={<RequireAuth />}>
          <Route element={<AppLayout />}>
            <Route path="/" element={<DashboardPage />} />
            <Route path="/properties" element={<PropertyListPage />} />
            <Route path="/properties/new" element={<PropertyFormPage />} />
            <Route path="/properties/:id/edit" element={<PropertyFormPage />} />
            <Route path="/properties/:id" element={<PropertyDetailPage />} />
            <Route path="/rooms" element={<RoomGridPage />} />
            <Route path="/contracts" element={<ContractListPage />} />
            <Route path="/contracts/new" element={<ContractCreatePage />} />
            <Route path="/contracts/:id" element={<ContractDetailPage />} />
            <Route path="/invoices" element={<InvoiceListPage />} />
            <Route path="/invoices/new" element={<InvoiceCreatePage />} />
            <Route path="/invoices/:id" element={<InvoiceDetailPage />} />
            <Route path="/clients" element={<ClientListPage />} />
            <Route path="/reports" element={<ReportsPage />} />
            <Route path="/profile" element={<ProfilePage />} />
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </Suspense>
  )
}
