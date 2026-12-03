using Microsoft.EntityFrameworkCore;

namespace MoneyFlow.Api;

public sealed class MoneyFlowDb(DbContextOptions<MoneyFlowDb> options) : DbContext(options)
{
    public DbSet<Cycle> Cycles => Set<Cycle>();
    public DbSet<Salary> Salaries => Set<Salary>();
    public DbSet<GiveAway> GiveAways => Set<GiveAway>();
    public DbSet<Deposit> Deposits => Set<Deposit>();
    public DbSet<WalletSwap> Swaps => Set<WalletSwap>();
    public DbSet<CashTaken> CashTaken => Set<CashTaken>();
    public DbSet<Spend> Spends => Set<Spend>();
    public DbSet<OtherSpend> OtherSpends => Set<OtherSpend>();
    public DbSet<OtherReturn> OtherReturns => Set<OtherReturn>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<LoanRepayment> Repayments => Set<LoanRepayment>();
    public DbSet<SavingsEntry> Savings => Set<SavingsEntry>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Cycle>().HasIndex(x => x.IsActive).IsUnique().HasFilter("\"IsActive\" = TRUE");
        model.Entity<CycleEntry>().UseTpcMappingStrategy();
        model.Entity<CycleEntry>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<Salary>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<Deposit>().Property(x => x.ToUpi).HasPrecision(18, 2);
        model.Entity<Deposit>().Property(x => x.ToUpiLight).HasPrecision(18, 2);
        model.Entity<CashTaken>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<Spend>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<Spend>().Property(x => x.Qty).HasPrecision(18, 3);
        model.Entity<OtherSpend>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<OtherReturn>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<Loan>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<LoanRepayment>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<SavingsEntry>().Property(x => x.Amount).HasPrecision(18, 2);
        model.Entity<CashTaken>().HasKey(x => x.Id);
        model.Entity<Spend>().HasOne(x => x.CashTaken).WithMany(x => x.Spends).HasForeignKey(x => x.CashTakenId);
        model.Entity<OtherSpend>().HasMany(x => x.Returns).WithOne(x => x.OtherSpend).HasForeignKey(x => x.OtherSpendId);
        model.Entity<Loan>().HasMany(x => x.Repayments).WithOne(x => x.Loan).HasForeignKey(x => x.LoanId);
        model.Entity<OtherSpend>().Ignore(x => x.Returned);
        model.Entity<OtherSpend>().Ignore(x => x.Left);
        model.Entity<Loan>().Ignore(x => x.Left);
    }

    public async Task<Cycle> EnsureActiveCycleAsync()
    {
        var cycle = await Cycles.SingleOrDefaultAsync(x => x.IsActive);
        if (cycle is not null) return cycle;
        cycle = new Cycle { StartedOn = DateOnly.FromDateTime(DateTime.UtcNow) };
        Cycles.Add(cycle);
        await SaveChangesAsync();
        return cycle;
    }

    public async Task<Cycle> ActiveCycleAsync() => await EnsureActiveCycleAsync();

    public async Task<List<WalletSnapshot>> GetWalletsAsync(long cycleId)
    {
        var salary = await Salaries.Where(x => x.CycleId == cycleId && x.Type == SalaryType.Cash).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var giveAways = await GiveAways.Where(x => x.CycleId == cycleId).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var deposits = await Deposits.Where(x => x.CycleId == cycleId).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var depositsUpi = await Deposits.Where(x => x.CycleId == cycleId).SumAsync(x => (decimal?)x.ToUpi) ?? 0;
        var depositsLight = await Deposits.Where(x => x.CycleId == cycleId).SumAsync(x => (decimal?)x.ToUpiLight) ?? 0;
        var swapsToUpi = await Swaps.Where(x => x.CycleId == cycleId && x.Direction == SwapDirection.CashToUPI).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var swapsToCash = await Swaps.Where(x => x.CycleId == cycleId && x.Direction == SwapDirection.UPIToCash).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var cashReturns = await OtherReturns.Where(x => x.Via == WalletKind.Cash && x.ArrivalCycleId == cycleId).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var upiReturns = await OtherReturns.Where(x => x.Via == WalletKind.UPI && x.ArrivalCycleId == cycleId).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var manualCashRepayments = await Repayments.Where(x => x.ArrivalCycleId == cycleId && x.Loan!.LinkedOtherSpendId == null && x.Loan.Type == WalletKind.Cash).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var manualUpiRepayments = await Repayments.Where(x => x.ArrivalCycleId == cycleId && x.Loan!.LinkedOtherSpendId == null && x.Loan.Type == WalletKind.UPI).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var spends = await Spends.Where(x => x.CycleId == cycleId).GroupBy(x => x.Method).Select(g => new { Method = g.Key, Amount = g.Sum(x => x.Amount) }).ToListAsync();
        var otherSpends = await OtherSpends.Where(x => x.CycleId == cycleId).GroupBy(x => x.AccountType).Select(g => new { Method = g.Key, Amount = g.Sum(x => x.Amount) }).ToListAsync();
        decimal Spent(WalletKind kind) => spends.Where(x => x.Method == kind).Sum(x => x.Amount) + otherSpends.Where(x => x.Method == kind).Sum(x => x.Amount);
        var cashTotal = salary - giveAways - deposits + swapsToCash - swapsToUpi + cashReturns + manualCashRepayments;
        var upiTotal = depositsUpi + swapsToUpi - swapsToCash + upiReturns + manualUpiRepayments;
        var lightTotal = depositsLight;
        return [Snapshot(WalletKind.Cash, cashTotal, Spent(WalletKind.Cash)), Snapshot(WalletKind.UPI, upiTotal, Spent(WalletKind.UPI)), Snapshot(WalletKind.UPILight, lightTotal, Spent(WalletKind.UPILight))];
    }

    private static WalletSnapshot Snapshot(WalletKind wallet, decimal total, decimal spent) => new(wallet, total, spent, total - spent);

    public async Task<List<CashTakenSnapshot>> GetCashTakenAsync(long? cycleId)
    {
        var query = CashTaken.AsNoTracking().AsQueryable();
        if (cycleId is long id) query = query.Where(x => x.CycleId == id);
        var entries = await query
            .OrderByDescending(x => x.Date)
            .Select(x => new { x.Id, x.Date, x.Amount })
            .ToListAsync();
        if (entries.Count == 0) return [];

        var ids = entries.Select(x => x.Id).ToList();
        var spentByCashTakenId = await Spends
            .Where(x => x.CashTakenId != null && ids.Contains(x.CashTakenId))
            .GroupBy(x => x.CashTakenId!)
            .Select(group => new { Id = group.Key, Spent = group.Sum(spend => spend.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Spent);

        return entries.Select(entry =>
        {
            var spent = spentByCashTakenId.GetValueOrDefault(entry.Id);
            return new CashTakenSnapshot(entry.Id, entry.Date, entry.Amount, spent, entry.Amount - spent);
        }).ToList();
    }

    public async Task<IResult> AddCycleEntryAsync(EntryInput input, Func<Cycle, DateOnly, decimal, GiveAway> create)
    {
        if (input.Amount <= 0) return Results.BadRequest("Amount must be positive.");
        var cycle = await ActiveCycleAsync();
        GiveAways.Add(create(cycle, input.Date, input.Amount));
        await SaveChangesAsync();
        return Results.Created("/api/giveaways", new { });
    }

    public async Task<DashboardSnapshot> GetDashboardAsync()
    {
        var cycle = await Cycles.SingleOrDefaultAsync(x => x.IsActive);
        var latestSalary = await Salaries.OrderByDescending(x => x.Date).FirstOrDefaultAsync();
        if (cycle is null) return new DashboardSnapshot(latestSalary, null, 0, [], [], [], await Loans.Include(x => x.Repayments).Where(x => x.Status == LoanStatus.Pending).ToListAsync(), await Savings.SumAsync(x => (decimal?)x.Amount) ?? 0);
        var salary = await Salaries.Where(x => x.CycleId == cycle.Id).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var giveAways = await GiveAways.Where(x => x.CycleId == cycle.Id).SumAsync(x => (decimal?)x.Amount) ?? 0;
        var taken = await GetCashTakenAsync(cycle.Id);
        var wallets = await GetWalletsAsync(cycle.Id);
        return new DashboardSnapshot(latestSalary, cycle.Id, salary - giveAways, wallets,
            await Spends.Where(x => x.CycleId == cycle.Id).OrderByDescending(x => x.Date).Take(6).ToListAsync(),
            taken.Where(x => x.Left > 0).ToList(),
            await Loans.Include(x => x.Repayments).Where(x => x.Status == LoanStatus.Pending).ToListAsync(),
            await Savings.SumAsync(x => (decimal?)x.Amount) ?? 0);
    }

    public async Task<List<LedgerEvent>> GetLedgerAsync(long cycleId)
    {
        var salary = await Salaries.Where(x => x.CycleId == cycleId).ToListAsync();
        var giveAways = await GiveAways.Where(x => x.CycleId == cycleId).ToListAsync();
        var events = salary.Select(x => (x.Date, Event: "Salary", Amount: x.Amount, Change: x.Amount))
            .Concat(giveAways.Select(x => (x.Date, Event: "Give-away", Amount: x.Amount, Change: -x.Amount)))
            .OrderBy(x => x.Date)
            .ToList();
        decimal balance = 0;
        return events.Select(x => { balance += x.Change; return new LedgerEvent(x.Date, x.Event, x.Amount, balance); }).ToList();
    }
}
