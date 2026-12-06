using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Finance;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Finance;

public sealed class FinanceReportingService(AppDbContext db, BranchScope branches, ICurrentUser user)
{
    public async Task<(bool Success, string? Error, Guid? ImportId, int Count)> ImportAsync(string kind, string fileName, Stream content, CancellationToken ct)
    {
        kind = kind.Trim();
        if (kind is not ("Bank" or "Gateway")) return (false, "Kind must be Bank or Gateway.", null, 0);
        using var memory = new MemoryStream(); await content.CopyToAsync(memory, ct);
        var bytes = memory.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var existing = await db.BankStatementImports.SingleOrDefaultAsync(x => x.FileHash == hash, ct);
        if (existing is not null) return (true, null, existing.Id, await db.BankStatementLines.CountAsync(x => x.ImportId == existing.Id, ct));
        var text = new UTF8Encoding(false, true).GetString(bytes);
        var rows = ParseCsv(text).ToArray();
        if (rows.Length < 2) return (false, "CSV must contain a header and at least one statement row.", null, 0);
        var headers = rows[0].Select((x, i) => (Name: x.Trim().ToLowerInvariant(), Index: i)).ToDictionary(x => x.Name, x => x.Index, StringComparer.Ordinal);
        if (!headers.TryGetValue("date", out var dateColumn) || !headers.TryGetValue("amount", out var amountColumn))
            return (false, "CSV requires date and amount columns.", null, 0);
        var referenceColumn = headers.GetValueOrDefault("reference", -1);
        var descriptionColumn = headers.GetValueOrDefault("description", -1);
        var currencyColumn = headers.GetValueOrDefault("currency", -1);
        var import = new BankStatementImport { Kind = kind, FileName = Path.GetFileName(fileName), FileHash = hash,
            ImportedByUserId = Guid.TryParse(user.UserId, out var actor) ? actor : null };
        var tenantCurrency = await db.Tenants.Select(x => x.Currency).SingleOrDefaultAsync(ct) ?? "NGN";
        foreach (var row in rows.Skip(1).Where(x => x.Any(cell => !string.IsNullOrWhiteSpace(cell))))
        {
            if (row.Length <= Math.Max(dateColumn, amountColumn) ||
                !DateOnly.TryParse(row[dateColumn], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
                !decimal.TryParse(row[amountColumn], NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount) || amount <= 0m)
                return (false, "Each CSV row must have a valid date and positive amount.", null, 0);
            import.Lines.Add(new BankStatementLine { StatementDate = date, Amount = decimal.Round(amount, 2),
                Currency = Cell(row, currencyColumn) ?? tenantCurrency, Reference = Cell(row, referenceColumn) ?? string.Empty,
                Description = Cell(row, descriptionColumn) ?? string.Empty });
        }
        if (import.Lines.Count == 0) return (false, "CSV contains no valid statement rows.", null, 0);
        db.BankStatementImports.Add(import); await db.SaveChangesAsync(ct);
        return (true, null, import.Id, import.Lines.Count);
    }

    public async Task<ReconciliationPage> ListReconciliationAsync(string? kind, string? status, DateOnly? from, DateOnly? to,
        int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.BankStatementLines.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(kind))
        {
            var importIds = db.BankStatementImports.Where(x => x.Kind == kind).Select(x => x.Id);
            query = query.Where(x => importIds.Contains(x.ImportId));
        }
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        if (from.HasValue) query = query.Where(x => x.StatementDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.StatementDate <= to.Value);
        var total = await query.LongCountAsync(ct);
        var rows = await query.OrderByDescending(x => x.StatementDate).ThenBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var kinds = await db.BankStatementImports.Where(x => rows.Select(r => r.ImportId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Kind, ct);
        return new(rows.Select(x => new ReconciliationLineResponse(x.Id, x.StatementDate, x.Amount, x.Currency, x.Reference,
            x.Description, x.Status, kinds[x.ImportId], x.MatchedPaymentId, x.MatchedLedgerEntryId)).ToArray(), page, pageSize, total);
    }

    public async Task<IReadOnlyList<ReconciliationSuggestion>> SuggestAsync(Guid lineId, CancellationToken ct)
    {
        var line = await db.BankStatementLines.SingleOrDefaultAsync(x => x.Id == lineId, ct);
        if (line is null || line.Status == "Matched") return [];
        if (await db.BankStatementImports.Where(x => x.Id == line.ImportId).Select(x => x.Kind).SingleAsync(ct) == "Bank")
        {
            var alreadyMatched = db.BankStatementLines.Where(x => x.Status == "Matched" && x.MatchedPaymentId != null).Select(x => x.MatchedPaymentId);
            var candidates = await db.Payments.AsNoTracking().Where(x => x.Status == Domain.Enums.PaymentState.Confirmed &&
                    (x.Method == Domain.Enums.PaymentMethod.BankTransfer || x.Method == Domain.Enums.PaymentMethod.Pos) &&
                    x.Currency == line.Currency && x.Amount == line.Amount && !alreadyMatched.Contains(x.Id))
                .Select(x => new ReconciliationSuggestion(x.Id, "Payment", DateOnly.FromDateTime(x.ConfirmedAtUtc ?? x.InitiatedAtUtc), x.Amount,
                    x.Currency, x.PayerReference ?? x.Reference, 0, false)).ToListAsync(ct);
            return candidates.Select(s => s with { DateDistanceDays = Math.Abs(s.Date.DayNumber - line.StatementDate.DayNumber),
                    ReferenceMatch = !string.IsNullOrWhiteSpace(line.Reference) && (s.Reference == line.Reference || s.Reference.Contains(line.Reference) || line.Reference.Contains(s.Reference)) })
                    .Where(s => s.DateDistanceDays <= 7).OrderByDescending(s => s.ReferenceMatch).ThenBy(s => s.DateDistanceDays).ToArray();
        }
        var clearing = await db.LedgerAccounts.Where(x => x.Code == "gateway-clearing").Select(x => x.Id).SingleOrDefaultAsync(ct);
        if (clearing == Guid.Empty) return [];
        var matchedIds = db.BankStatementLines.Where(x => x.Status == "Matched" && x.MatchedLedgerEntryId != null).Select(x => x.MatchedLedgerEntryId);
        var entries = await db.LedgerEntries.AsNoTracking().Where(x => x.LedgerAccountId == clearing && x.Currency == line.Currency &&
                x.Debit > 0m && !matchedIds.Contains(x.Id) && x.EntryDate >= line.StatementDate.AddDays(-7) && x.EntryDate <= line.StatementDate.AddDays(7))
            .Select(x => new { x.Id, x.EntryDate, Amount = x.Debit, x.Currency, x.PaymentId }).ToListAsync(ct);
        var gatewayPaymentIds = entries.Where(e => e.PaymentId.HasValue).Select(e => e.PaymentId!.Value).Distinct().ToArray();
        var paymentRefs = await db.Payments.Where(x => gatewayPaymentIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.PayerReference ?? x.Reference, ct);
        return entries.Select(x => new ReconciliationSuggestion(x.Id, "GatewayClearing", x.EntryDate, x.Amount, x.Currency,
                x.PaymentId.HasValue && paymentRefs.TryGetValue(x.PaymentId.Value, out var reference) ? reference : string.Empty,
                Math.Abs(x.EntryDate.DayNumber - line.StatementDate.DayNumber), false))
            .Where(x => x.Amount == line.Amount).OrderBy(x => x.DateDistanceDays).ToArray();
    }

    public async Task<(bool Success, string? Error)> MatchAsync(Guid lineId, Guid targetId, CancellationToken ct)
    {
        var line = await db.BankStatementLines.SingleOrDefaultAsync(x => x.Id == lineId, ct);
        if (line is null) return (false, "NOT_FOUND");
        if (line.Status == "Matched") return (false, "ALREADY_MATCHED");
        var kind = await db.BankStatementImports.Where(x => x.Id == line.ImportId).Select(x => x.Kind).SingleAsync(ct);
        if (kind == "Bank")
        {
            var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == targetId && x.Status == Domain.Enums.PaymentState.Confirmed &&
                (x.Method == Domain.Enums.PaymentMethod.BankTransfer || x.Method == Domain.Enums.PaymentMethod.Pos), ct);
            if (payment is null || payment.Amount != line.Amount || payment.Currency != line.Currency ||
                await db.BankStatementLines.AnyAsync(x => x.Status == "Matched" && x.MatchedPaymentId == targetId, ct)) return (false, "INVALID_MATCH");
            line.MatchedPaymentId = targetId;
        }
        else
        {
            var entry = await (from e in db.LedgerEntries join a in db.LedgerAccounts on e.LedgerAccountId equals a.Id
                where e.Id == targetId && a.Code == "gateway-clearing" && e.Currency == line.Currency && e.Debit == line.Amount
                select e).SingleOrDefaultAsync(ct);
            if (entry is null || await db.BankStatementLines.AnyAsync(x => x.Status == "Matched" && x.MatchedLedgerEntryId == targetId, ct)) return (false, "INVALID_MATCH");
            line.MatchedLedgerEntryId = targetId;
        }
        line.Status = "Matched"; line.MatchedAtUtc = DateTime.UtcNow;
        line.MatchedByUserId = Guid.TryParse(user.UserId, out var actor) ? actor : null;
        await db.SaveChangesAsync(ct); return (true, null);
    }

    public async Task<bool> UnmatchAsync(Guid lineId, CancellationToken ct)
    {
        var line = await db.BankStatementLines.SingleOrDefaultAsync(x => x.Id == lineId && x.Status == "Matched", ct);
        if (line is null) return false;
        line.Status = "Unmatched"; line.MatchedPaymentId = null; line.MatchedLedgerEntryId = null; line.MatchedAtUtc = null; line.MatchedByUserId = null;
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<TaxSummaryResponse> TaxSummaryAsync(DateOnly from, DateOnly to, Guid? branchId, CancellationToken ct)
    {
        var tenant = await db.Tenants.Select(x => new { x.Currency }).SingleAsync(ct);
        var settings = await db.TenantSettings.Where(x => x.Key == "VatEnabled" || x.Key == "VatRate" || x.Key == "PricesIncludeVat")
            .ToDictionaryAsync(x => x.Key, x => x.Value, ct);
        var accountId = await db.LedgerAccounts.Where(x => x.Code == "tax-payable").Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        var query = db.LedgerEntries.AsNoTracking().Where(x => x.EntryDate >= from && x.EntryDate <= to);
        if (accountId.HasValue) query = query.Where(x => x.LedgerAccountId == accountId.Value);
        else query = query.Where(_ => false);
        if (branchId.HasValue)
        {
            if (!await branches.CanAccessAsync(branchId.Value, ct)) return new(from, to, false, 0m, false, 0m, tenant.Currency, []);
            query = query.Where(x => x.BranchId == branchId);
        }
        else if (!branches.CanViewAll && !branches.CanManageAll)
        {
            if (!Guid.TryParse(user.UserId, out var uid)) query = query.Where(_ => false);
            else { var assignments = db.UserBranches.Where(x => x.UserId == uid).Select(x => x.BranchId); query = query.Where(x => x.BranchId.HasValue && assignments.Contains(x.BranchId.Value)); }
        }
        var taxLines = await query.Select(x => new { x.BranchId, x.Credit, x.Debit }).ToListAsync(ct);
        var grouped = taxLines.GroupBy(x => x.BranchId)
            .Select(g => new TaxBranchTotal(g.Key, g.Sum(x => x.Credit - x.Debit), tenant.Currency)).ToList();
        var rate = decimal.TryParse(settings.GetValueOrDefault("VatRate"), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0m;
        return new(from, to, bool.TryParse(settings.GetValueOrDefault("VatEnabled"), out var enabled) && enabled, rate,
            bool.TryParse(settings.GetValueOrDefault("PricesIncludeVat"), out var inclusive) && inclusive,
            grouped.Sum(x => x.TaxCollected), tenant.Currency, grouped);
    }

    public async Task<OutstandingSummaryResponse> OutstandingAsync(DateOnly? asOf, Guid? branchId, CancellationToken ct)
    {
        var today = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var currency = await db.Tenants.Select(x => x.Currency).SingleOrDefaultAsync(ct) ?? "NGN";
        var query = branches.ForUserBranches(db.Orders.AsNoTracking()).Where(x => x.BalanceDue > 0m &&
            x.Status != Domain.Enums.OrderStatus.Cancelled && x.Status != Domain.Enums.OrderStatus.Refunded);
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId.Value);
        var rows = await query.Select(x => new { x.Id, x.OrderNumber, x.RecipientName, x.CustomerId, x.BranchId, x.CreatedAt, x.BalanceDue })
            .OrderByDescending(x => x.BalanceDue).ToListAsync(ct);
        var orders = new List<OutstandingOrderResponse>();
        foreach (var row in rows)
        {
            var name = row.RecipientName ?? (row.CustomerId.HasValue ? await db.Customers.Where(x => x.Id == row.CustomerId).Select(x => x.Name).SingleOrDefaultAsync(ct) : null) ?? "Customer";
            var age = Math.Max(0, today.DayNumber - DateOnly.FromDateTime(row.CreatedAt).DayNumber);
            var bucket = age <= 30 ? "0-30" : age <= 60 ? "31-60" : age <= 90 ? "61-90" : "90+";
            orders.Add(new(row.Id, row.OrderNumber, name, row.BranchId, DateOnly.FromDateTime(row.CreatedAt), age, row.BalanceDue, currency, bucket));
        }
        var buckets = new Dictionary<string, decimal> { ["0-30"] = 0m, ["31-60"] = 0m, ["61-90"] = 0m, ["90+"] = 0m };
        foreach (var order in orders) buckets[order.AgeBucket] += order.BalanceDue;
        return new(orders.Sum(x => x.BalanceDue), currency, buckets, orders);
    }

    public async Task<IReadOnlyList<FinancePeriodResponse>> ListPeriodsAsync(CancellationToken ct) =>
        await db.FinancePeriods.AsNoTracking().OrderByDescending(x => x.StartDate).Select(x => ToPeriod(x)).ToListAsync(ct);

    public async Task<(FinancePeriodResponse? Period, string? Error)> ClosePeriodAsync(DateOnly start, DateOnly end, CancellationToken ct)
    {
        if (start > end) return (null, "INVALID_RANGE");
        if (await db.FinancePeriods.AnyAsync(x => x.IsLocked && x.StartDate <= end && x.EndDate >= start, ct)) return (null, "OVERLAP");
        var period = new FinancePeriod { StartDate = start, EndDate = end, IsLocked = true,
            ClosedByUserId = Guid.TryParse(user.UserId, out var actor) ? actor : null, ClosedAtUtc = DateTime.UtcNow };
        db.FinancePeriods.Add(period);
        db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, UserId = period.ClosedByUserId,
            Action = "finance.period.closed", Entity = "FinancePeriod", EntityId = period.Id, At = DateTime.UtcNow,
            AfterJson = System.Text.Json.JsonSerializer.Serialize(new { period.StartDate, period.EndDate }) });
        await db.SaveChangesAsync(ct); return (ToPeriod(period), null);
    }

    public async Task<FinancePeriodResponse?> ReopenPeriodAsync(Guid id, string reason, CancellationToken ct)
    {
        var period = await db.FinancePeriods.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (period is null || !period.IsLocked || string.IsNullOrWhiteSpace(reason) || reason.Length > 300) return null;
        period.IsLocked = false; period.ReopenedByUserId = Guid.TryParse(user.UserId, out var actor) ? actor : null;
        period.ReopenedAtUtc = DateTime.UtcNow; period.ReopenReason = reason.Trim();
        db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, UserId = period.ReopenedByUserId,
            Action = "finance.period.reopened", Entity = "FinancePeriod", EntityId = period.Id, At = DateTime.UtcNow,
            AfterJson = System.Text.Json.JsonSerializer.Serialize(new { period.StartDate, period.EndDate, period.ReopenReason }) });
        await db.SaveChangesAsync(ct); return ToPeriod(period);
    }

    public async Task<byte[]> ExportTaxAsync(DateOnly from, DateOnly to, Guid? branchId, bool excel, CancellationToken ct)
    {
        var summary = await TaxSummaryAsync(from, to, branchId, ct);
        var rows = new List<string[]> { new[] { "BranchId", "TaxCollected", "Currency" } };
        rows.AddRange(summary.Branches.Select(x => new[] { x.BranchId?.ToString() ?? "All", x.TaxCollected.ToString("0.00", CultureInfo.InvariantCulture), x.Currency }));
        rows.Add(["Total", summary.TaxCollected.ToString("0.00", CultureInfo.InvariantCulture), summary.Currency]);
        return excel ? ToXlsx("Tax summary", rows) : ToCsv(rows);
    }

    public async Task<byte[]> ExportReconciliationAsync(string? kind, string? status, DateOnly? from, DateOnly? to, bool excel, CancellationToken ct)
    {
        var first = await ListReconciliationAsync(kind, status, from, to, 1, 100, ct);
        var all = first.Items.ToList();
        for (var pageNumber = 2; all.Count < first.TotalCount; pageNumber++)
            all.AddRange((await ListReconciliationAsync(kind, status, from, to, pageNumber, 100, ct)).Items);
        var rows = new List<string[]> { new[] { "Date", "Kind", "Amount", "Currency", "Reference", "Description", "Status", "PaymentId", "LedgerEntryId" } };
        rows.AddRange(all.Select(x => new[] { x.Date.ToString("yyyy-MM-dd"), x.Kind, x.Amount.ToString("0.00", CultureInfo.InvariantCulture), x.Currency, x.Reference, x.Description, x.Status, x.PaymentId?.ToString() ?? "", x.LedgerEntryId?.ToString() ?? "" }));
        return excel ? ToXlsx("Reconciliation", rows) : ToCsv(rows);
    }

    private static FinancePeriodResponse ToPeriod(FinancePeriod x) => new(x.Id, x.StartDate, x.EndDate, x.IsLocked, x.ClosedByUserId, x.ClosedAtUtc, x.ReopenedByUserId, x.ReopenedAtUtc, x.ReopenReason);
    private static string? Cell(string[] row, int index) => index >= 0 && index < row.Length ? row[index].Trim() : null;
    private static IEnumerable<string[]> ParseCsv(string csv)
    {
        var row = new List<string>(); var cell = new StringBuilder(); var quoted = false;
        for (var i = 0; i < csv.Length; i++)
        {
            var c = csv[i];
            if (c == '"' && quoted && i + 1 < csv.Length && csv[i + 1] == '"') { cell.Append('"'); i++; }
            else if (c == '"') quoted = !quoted;
            else if (c == ',' && !quoted) { row.Add(cell.ToString()); cell.Clear(); }
            else if ((c == '\n' || c == '\r') && !quoted)
            {
                if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear(); yield return row.ToArray(); row.Clear();
            }
            else cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); yield return row.ToArray(); }
    }
    private static byte[] ToCsv(IEnumerable<string[]> rows)
    {
        var content = Encoding.UTF8.GetBytes(string.Join("\r\n", rows.Select(row => string.Join(",", row.Select(CsvCell)))) + "\r\n");
        return Encoding.UTF8.GetPreamble().Concat(content).ToArray();
    }
    private static string CsvCell(string value) => value.Contains(',') || value.Contains('"') || value.Contains('\n') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    private static byte[] ToXlsx(string title, IReadOnlyList<string[]> rows)
    {
        using var memory = new MemoryStream(); using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            Write(zip, "[Content_Types].xml", "<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Write(zip, "_rels/.rels", "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Write(zip, "xl/workbook.xml", $"<?xml version=\"1.0\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"{Xml(title)}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Write(zip, "xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            var sheet = new StringBuilder("<?xml version=\"1.0\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
            for (var r = 0; r < rows.Count; r++) { sheet.Append($"<row r=\"{r + 1}\">"); for (var c = 0; c < rows[r].Length; c++) sheet.Append($"<c r=\"{Column(c)}{r + 1}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Xml(rows[r][c])}</t></is></c>"); sheet.Append("</row>"); }
            sheet.Append("</sheetData></worksheet>"); Write(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
        }
        return memory.ToArray();
    }
    private static string Column(int index) { var result = ""; for (index++; index > 0; index = (index - 1) / 26) result = (char)('A' + (index - 1) % 26) + result; return result; }
    private static string Xml(string value) => System.Security.SecurityElement.Escape(value) ?? "";
    private static void Write(ZipArchive zip, string path, string content) { using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false)); writer.Write(content); }
}
