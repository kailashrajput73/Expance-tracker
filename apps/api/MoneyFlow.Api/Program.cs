using Microsoft.EntityFrameworkCore;
using MoneyFlow.Api;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("MoneyFlow")
    ?? "Host=localhost;Port=5432;Database=money_flow;Username=postgres;Password=postgres";
builder.Services.AddDbContext<MoneyFlowDb>(options => options.UseNpgsql(connection));
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});
var allowedOrigins = builder.Configuration["AllowedOrigins"]?
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? ["http://localhost:3000"];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()));
builder.Services.AddEndpointsApiExplorer();

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port)) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
var app = builder.Build();
app.UseCors();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MoneyFlowDb>();
    await db.Database.EnsureCreatedAsync();
    await db.EnsureActiveCycleAsync();
}

app.MapGet("/api/dashboard", async (MoneyFlowDb db) => await db.GetDashboardAsync());
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/api/cycles", async (MoneyFlowDb db) => await db.Cycles.OrderByDescending(x => x.StartedOn).ToListAsync());
app.MapGet("/api/salary", async (long? cycleId, MoneyFlowDb db) => await db.Salaries.Where(x => cycleId == null || x.CycleId == cycleId).OrderByDescending(x => x.Date).ToListAsync());
app.MapPost("/api/salary", async (SalaryInput input, MoneyFlowDb db) =>
{
    if (input.Amount <= 0) return Results.BadRequest("Salary amount must be positive.");
    var oldCycle = await db.Cycles.SingleOrDefaultAsync(x => x.IsActive);
    if (oldCycle is not null)
    {
        var balance = await db.GetWalletsAsync(oldCycle.Id);
        foreach (var wallet in balance.Where(x => x.Left > 0))
            db.Savings.Add(new SavingsEntry { Date = input.Date, CycleId = oldCycle.Id, Wallet = wallet.Wallet, Amount = wallet.Left });
        oldCycle.IsActive = false;
        oldCycle.ClosedOn = input.Date;
    }
    var cycle = new Cycle { StartedOn = input.Date };
    db.Cycles.Add(cycle);
    db.Salaries.Add(new Salary { Date = input.Date, Amount = input.Amount, Type = input.Type, Cycle = cycle });
    await db.SaveChangesAsync();
    return Results.Created("/api/salary", new { cycle.Id });
});
app.MapGet("/api/giveaways", async (int? cycleId, MoneyFlowDb db) => await db.GiveAways.Where(x => cycleId == null || x.CycleId == cycleId).OrderByDescending(x => x.Date).ToListAsync());
app.MapPost("/api/giveaways", async (EntryInput input, MoneyFlowDb db) => await db.AddCycleEntryAsync(input, (cycle, date, amount) => new GiveAway { CycleId = cycle.Id, Date = date, Amount = amount }));
app.MapGet("/api/deposits", async (int? cycleId, MoneyFlowDb db) => await db.Deposits.Where(x => cycleId == null || x.CycleId == cycleId).OrderByDescending(x => x.Date).ToListAsync());
app.MapPost("/api/deposits", async (DepositInput input, MoneyFlowDb db) =>
{
    var cycle = await db.ActiveCycleAsync();
    if (input.Amount <= 0 || input.ToUpi < 0 || input.ToUpiLight < 0 || input.ToUpi + input.ToUpiLight != input.Amount) return Results.BadRequest("The UPI and UPI Light split must equal the deposit amount.");
    db.Deposits.Add(new Deposit { CycleId = cycle.Id, Date = input.Date, Amount = input.Amount, ToUpi = input.ToUpi, ToUpiLight = input.ToUpiLight });
    await db.SaveChangesAsync();
    return Results.Created("/api/deposits", new { });
});
app.MapGet("/api/transactions", async (int? cycleId, MoneyFlowDb db) => await db.Swaps.Where(x => cycleId == null || x.CycleId == cycleId).OrderByDescending(x => x.Date).ToListAsync());
app.MapPost("/api/transactions", async (SwapInput input, MoneyFlowDb db) =>
{
    if (input.Amount <= 0 || string.IsNullOrWhiteSpace(input.Note)) return Results.BadRequest("Amount and reason are required.");
    var cycle = await db.ActiveCycleAsync();
    db.Swaps.Add(new WalletSwap { CycleId = cycle.Id, Date = input.Date, Amount = input.Amount, Person = input.Person, Direction = input.Direction, Note = input.Note });
    await db.SaveChangesAsync();
    return Results.Created("/api/transactions", new { });
});
app.MapGet("/api/cash-taken", async (int? cycleId, MoneyFlowDb db) => await db.GetCashTakenAsync(cycleId));
app.MapPost("/api/cash-taken", async (CashTakenInput input, MoneyFlowDb db) =>
{
    if (input.Amount <= 0) return Results.BadRequest("Amount must be positive.");
    var cycle = await db.ActiveCycleAsync();
    var cashLeft = (await db.GetWalletsAsync(cycle.Id)).Single(x => x.Wallet == WalletKind.Cash).Left;
    var cashTaken = await db.GetCashTakenAsync(cycle.Id);
    var alreadyAssigned = cashTaken.Sum(x => x.Left);
    if (input.Amount > cashLeft - alreadyAssigned) return Results.BadRequest("Amount exceeds cash that is available to assign.");
    var entry = new CashTaken { Id = $"CT-{Guid.NewGuid():N}"[..15].ToUpperInvariant(), CycleId = cycle.Id, Date = input.Date, Amount = input.Amount };
    db.CashTaken.Add(entry);
    await db.SaveChangesAsync();
    return Results.Created("/api/cash-taken", entry);
});
app.MapGet("/api/spends", async (int? cycleId, MoneyFlowDb db) => await db.Spends.Where(x => cycleId == null || x.CycleId == cycleId).OrderByDescending(x => x.Date).ToListAsync());
app.MapPost("/api/spends", async (SpendInput input, MoneyFlowDb db) =>
{
    if (input.Amount <= 0 || input.Qty <= 0) return Results.BadRequest("Quantity and amount must be positive.");
    var cycle = await db.ActiveCycleAsync();
    if (input.Method == WalletKind.Cash)
    {
        if (string.IsNullOrWhiteSpace(input.CashTakenId)) return Results.BadRequest("Choose a Cash Taken ID for cash spends.");
        var taken = await db.CashTaken.Include(x => x.Spends).SingleOrDefaultAsync(x => x.Id == input.CashTakenId && x.CycleId == cycle.Id);
        if (taken is null || taken.Amount - taken.Spends.Sum(x => x.Amount) < input.Amount) return Results.BadRequest("That Cash Taken ID does not have enough left.");
    }
    db.Spends.Add(new Spend { CycleId = cycle.Id, Date = input.Date, Item = input.Item, Qty = input.Qty, Amount = input.Amount, Method = input.Method, CashTakenId = input.CashTakenId });
    await db.SaveChangesAsync();
    return Results.Created("/api/spends", new { });
});
app.MapGet("/api/spends-other", async (int? cycleId, MoneyFlowDb db) => await db.OtherSpends.Include(x => x.Returns).Where(x => cycleId == null || x.CycleId == cycleId).OrderByDescending(x => x.Date).ToListAsync());
app.MapPost("/api/spends-other", async (OtherSpendInput input, MoneyFlowDb db) =>
{
    if (input.Amount <= 0) return Results.BadRequest("Amount must be positive.");
    var cycle = await db.ActiveCycleAsync();
    var record = new OtherSpend { CycleId = cycle.Id, Date = input.Date, Item = input.Item, Amount = input.Amount, Person = input.Person, Account = "Current", AccountType = input.AccountType, Status = OtherSpendStatus.Pending };
    db.OtherSpends.Add(record);
    await db.SaveChangesAsync();
    return Results.Created("/api/spends-other", new { record.Id });
});
app.MapPost("/api/spends-other/{id:long}/returns", async (long id, ReturnInput input, MoneyFlowDb db) =>
{
    var record = await db.OtherSpends.SingleOrDefaultAsync(x => x.Id == id);
    if (record is null || record.Status != OtherSpendStatus.Pending) return Results.BadRequest("This record is closed to returns.");
    var returned = await db.OtherReturns.Where(x => x.OtherSpendId == id).SumAsync(x => (decimal?)x.Amount) ?? 0;
    if (input.Amount <= 0 || returned + input.Amount > record.Amount) return Results.BadRequest("Return exceeds the outstanding amount.");
    var activeCycle = await db.ActiveCycleAsync();
    db.OtherReturns.Add(new OtherReturn { OtherSpendId = id, ArrivalCycleId = activeCycle.Id, Date = input.Date, Amount = input.Amount, Via = input.Via });
    if (returned + input.Amount == record.Amount) record.Status = OtherSpendStatus.Returned;
    await db.SaveChangesAsync();
    return Results.Created($"/api/spends-other/{id}/returns", new { });
});
app.MapPatch("/api/spends-other/{id:long}/not-returned", async (long id, MoneyFlowDb db) =>
{
    var record = await db.OtherSpends.SingleOrDefaultAsync(x => x.Id == id);
    if (record is null || record.Status != OtherSpendStatus.Pending) return Results.BadRequest("Record is not pending.");
    record.Status = OtherSpendStatus.NotReturned;
    db.Loans.Add(new Loan { Date = record.Date, Person = record.Person, Amount = record.Amount, Type = record.AccountType, Status = LoanStatus.Pending, LinkedOtherSpendId = record.Id });
    await db.SaveChangesAsync();
    return Results.NoContent();
});
app.MapPost("/api/loans", async (LoanInput input, MoneyFlowDb db) =>
{
    if (input.Amount <= 0 || input.Type == WalletKind.UPILight) return Results.BadRequest("Enter a positive amount and choose Cash or UPI.");
    var loan = new Loan { Date = input.Date, Person = input.Person, Amount = input.Amount, Type = input.Type, Status = LoanStatus.Pending };
    db.Loans.Add(loan);
    await db.SaveChangesAsync();
    return Results.Created("/api/loans", new { loan.Id });
});
app.MapGet("/api/loans", async (MoneyFlowDb db) => await db.Loans.Include(x => x.Repayments).OrderByDescending(x => x.Date).ToListAsync());
app.MapPost("/api/loans/{id:long}/repayments", async (long id, RepaymentInput input, MoneyFlowDb db) =>
{
    var loan = await db.Loans.Include(x => x.Repayments).SingleOrDefaultAsync(x => x.Id == id);
    if (loan is null || loan.Status == LoanStatus.Paid) return Results.BadRequest("Loan is already closed.");
    if (input.Amount <= 0 || loan.Repayments.Sum(x => x.Amount) + input.Amount > loan.Amount) return Results.BadRequest("Repayment amount is invalid.");
    var activeCycle = await db.ActiveCycleAsync();
    db.Repayments.Add(new LoanRepayment { LoanId = id, ArrivalCycleId = activeCycle.Id, Date = input.Date, Amount = input.Amount });
    if (loan.Repayments.Sum(x => x.Amount) + input.Amount == loan.Amount) loan.Status = LoanStatus.Paid;
    if (loan.LinkedOtherSpendId is long otherId)
    {
        db.OtherReturns.Add(new OtherReturn { OtherSpendId = otherId, ArrivalCycleId = activeCycle.Id, Date = input.Date, Amount = input.Amount, Via = loan.Type == WalletKind.UPILight ? WalletKind.UPI : loan.Type });
        var original = await db.OtherSpends.SingleAsync(x => x.Id == otherId);
        if (loan.Status == LoanStatus.Paid) original.Status = OtherSpendStatus.Returned;
    }
    await db.SaveChangesAsync();
    return Results.Created($"/api/loans/{id}/repayments", new { });
});
app.MapGet("/api/returns", async (MoneyFlowDb db) => await db.OtherReturns.Include(x => x.OtherSpend).OrderByDescending(x => x.Date).Select(x => new { x.Id, x.Date, Person = x.OtherSpend!.Person, x.Amount, x.Via, x.OtherSpendId }).ToListAsync());
app.MapGet("/api/savings", async (MoneyFlowDb db) => new { Total = await db.Savings.SumAsync(x => (decimal?)x.Amount) ?? 0, Entries = await db.Savings.OrderByDescending(x => x.Date).ToListAsync() });
app.MapGet("/api/ledger/{cycleId:long}", async (long cycleId, MoneyFlowDb db) => await db.GetLedgerAsync(cycleId));

app.Run();
