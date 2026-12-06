import { notFound } from "next/navigation";
import { CustomerDashboardOverview, CustomerOrderDetailExperience, CustomerOrdersExperience } from "@/components/account/customer-dashboard-experience";
import { CustomerAddressesPage, CustomerNotificationsPage, CustomerPrivacyPage, CustomerProfilePage, CustomerReviewsPage, CustomerSpecialDatesPage, CustomerSupportPage, CustomerTransactionsPage, CustomerWalletPage } from "@/components/account/customer-portal-pages";

export default async function AccountPage({ params }: { params: Promise<{ path?: string[] }> }) {
  const { path = [] } = await params;
  if (path.length === 0) return <CustomerDashboardOverview/>;
  if (path.length === 1 && path[0] === "orders") return <CustomerOrdersExperience/>;
  if (path.length === 2 && path[0] === "orders") return <CustomerOrderDetailExperience orderId={path[1]}/>;
  if (path.length === 1 && path[0] === "transactions") return <CustomerTransactionsPage/>;
  if (path.length === 1 && path[0] === "wallet") return <CustomerWalletPage/>;
  if (path.length === 1 && path[0] === "addresses") return <CustomerAddressesPage/>;
  if (path.length === 1 && path[0] === "special-dates") return <CustomerSpecialDatesPage/>;
  if (path.length === 1 && path[0] === "reviews") return <CustomerReviewsPage/>;
  if (path.length === 1 && path[0] === "support") return <CustomerSupportPage/>;
  if (path.length === 1 && path[0] === "notifications") return <CustomerNotificationsPage/>;
  if (path.length === 1 && path[0] === "profile") return <CustomerProfilePage/>;
  if (path.length === 1 && path[0] === "privacy") return <CustomerPrivacyPage/>;
  notFound();
}
