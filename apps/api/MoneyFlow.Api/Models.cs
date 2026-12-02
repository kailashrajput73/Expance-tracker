namespace MoneyFlow.Api;

public enum SalaryType { Cash, Bank }
public enum WalletKind { Cash, UPI, UPILight }
public enum SwapDirection { CashToUPI, UPIToCash }
public enum OtherSpendStatus { Pending, Returned, NotReturned }
public enum LoanStatus { Pending, Paid }

public sealed class Cycle
{
    public long Id { get; set; }
    public DateOnly StartedOn { get; set; }
    public DateOnly? ClosedOn { get; set; }
    public bool IsActive { get; set; } = true;
    public List<Salary> Salaries { get; set; } = [];
}

public sealed class Salary
{
    public long Id { get; set; }
    public long CycleId { get; set; }
    public Cycle? Cycle { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public SalaryType Type { get; set; }
}

public abstract class CycleEntry
{
    public long Id { get; set; }
    public long CycleId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
}

public sealed class GiveAway : CycleEntry { }

public sealed class Deposit : CycleEntry
{
    public decimal ToUpi { get; set; }
    public decimal ToUpiLight { get; set; }
}

public sealed class WalletSwap : CycleEntry
{
    public string Person { get; set; } = "";
    public SwapDirection Direction { get; set; }
    public string Note { get; set; } = "";
}

public sealed class CashTaken
{
    public string Id { get; set; } = "";
    public long CycleId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public List<Spend> Spends { get; set; } = [];
}

public sealed class Spend
{
    public long Id { get; set; }
    public long CycleId { get; set; }
    public DateOnly Date { get; set; }
    public string Item { get; set; } = "";
    public decimal Qty { get; set; }
    public decimal Amount { get; set; }
    public WalletKind Method { get; set; }
    public string? CashTakenId { get; set; }
    public CashTaken? CashTaken { get; set; }
}

public sealed class OtherSpend
{
    public long Id { get; set; }
    public long CycleId { get; set; }
    public DateOnly Date { get; set; }
    public string Item { get; set; } = "";
    public decimal Amount { get; set; }
    public string Person { get; set; } = "";
    public string Account { get; set; } = "Current";
    public WalletKind AccountType { get; set; }
    public OtherSpendStatus Status { get; set; }
    public List<OtherReturn> Returns { get; set; } = [];
    public decimal Returned => Returns.Sum(x => x.Amount);
    public decimal Left => Amount - Returned;
}

public sealed class OtherReturn
{
    public long Id { get; set; }
    public long OtherSpendId { get; set; }
    public OtherSpend? OtherSpend { get; set; }
    public long ArrivalCycleId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public WalletKind Via { get; set; }
}

public sealed class Loan
{
    public long Id { get; set; }
    public DateOnly Date { get; set; }
    public string Person { get; set; } = "";
    public decimal Amount { get; set; }
    public WalletKind Type { get; set; }
    public LoanStatus Status { get; set; }
    public long? LinkedOtherSpendId { get; set; }
    public List<LoanRepayment> Repayments { get; set; } = [];
    public decimal Left => Amount - Repayments.Sum(x => x.Amount);
}

public sealed class LoanRepayment
{
    public long Id { get; set; }
    public long LoanId { get; set; }
    public Loan? Loan { get; set; }
    public long ArrivalCycleId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
}

public sealed class SavingsEntry
{
    public long Id { get; set; }
    public DateOnly Date { get; set; }
    public long CycleId { get; set; }
    public WalletKind Wallet { get; set; }
    public decimal Amount { get; set; }
}

public sealed record SalaryInput(DateOnly Date, decimal Amount, SalaryType Type);
public sealed record EntryInput(DateOnly Date, decimal Amount);
public sealed record DepositInput(DateOnly Date, decimal Amount, decimal ToUpi, decimal ToUpiLight);
public sealed record SwapInput(DateOnly Date, decimal Amount, string Person, SwapDirection Direction, string Note);
public sealed record CashTakenInput(DateOnly Date, decimal Amount);
public sealed record SpendInput(DateOnly Date, string Item, decimal Qty, decimal Amount, WalletKind Method, string? CashTakenId);
public sealed record OtherSpendInput(DateOnly Date, string Item, decimal Amount, string Person, WalletKind AccountType);
public sealed record ReturnInput(DateOnly Date, decimal Amount, WalletKind Via);
public sealed record LoanInput(DateOnly Date, string Person, decimal Amount, WalletKind Type);
public sealed record RepaymentInput(DateOnly Date, decimal Amount);
public sealed record WalletSnapshot(WalletKind Wallet, decimal Total, decimal Spent, decimal Left);
public sealed record CashTakenSnapshot(string Id, DateOnly Date, decimal Amount, decimal Spent, decimal Left);
public sealed record DashboardSnapshot(object? LatestSalary, long? CycleId, decimal BalanceAfterGiveAway, List<WalletSnapshot> Wallets, List<Spend> RecentSpends, List<CashTakenSnapshot> ActiveCashTaken, List<Loan> PendingLoans, decimal Savings);
public sealed record LedgerEvent(DateOnly Date, string Event, decimal Amount, decimal Balance);
