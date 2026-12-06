import { AccessDenied } from "@/components/admin/access-denied";
import { getStaffPermissions } from "@/components/admin/can";
import { FinanceWorkspace, type FinanceSection } from "@/components/admin/finance/finance-workspace";

const access: Record<FinanceSection, string[]> = {
  refunds: ["refunds.request", "refunds.approve"],
  expenses: ["expenses.view", "finance.view", "finance.view-branch"],
  "cash-ups": ["cash-ups.view", "finance.view", "finance.view-branch"],
  ledger: ["ledger.view", "finance.view", "finance.view-branch"],
  reconciliation: ["reconciliation.view", "finance.view"],
  tax: ["finance.reports", "finance.view", "finance.view-branch"],
  outstanding: ["finance.reports", "finance.view", "finance.view-branch"],
  periods: ["finance.period.close", "finance.period.reopen", "finance.view"],
};

export async function FinancePage({ section }: { section: FinanceSection }) {
  const permissions = await getStaffPermissions();
  if (!access[section].some(x => permissions.includes(x))) return <AccessDenied />;
  return <FinanceWorkspace section={section}
    canRequestRefund={permissions.includes("refunds.request")}
    canApproveRefund={permissions.includes("refunds.approve")}
    canManageExpense={permissions.includes("expenses.manage")}
    canApproveExpense={permissions.includes("expenses.approve")}
    canCloseCashUp={permissions.includes("cash-ups.close")}
    canApproveCashUp={permissions.includes("cash-ups.approve")}
    canManageReconciliation={permissions.includes("reconciliation.manage")}
    canClosePeriod={permissions.includes("finance.period.close")}
    canReopenPeriod={permissions.includes("finance.period.reopen")} />;
}
