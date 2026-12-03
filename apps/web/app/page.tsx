"use client";

import { useCallback, useEffect, useMemo, useState } from "react";

const API = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5080";
const sections = ["Overview", "Salary", "Give-away", "Balance ledger", "Returns", "Deposits", "Wallets", "Transactions", "Cash taken", "Spends", "Spends other", "Loan tracker", "Savings"];
type Wallet = { wallet: string; total: number; spent: number; left: number };
type CashTaken = { id: string; date: string; amount: number; spent: number; left: number };
type Spend = { date: string; item: string; amount: number; method: string };
type Loan = { id: number; person: string; amount: number; left: number; status: string };
type Dashboard = { latestSalary: { amount: number; date: string; type: string } | null; cycleId: number | null; balanceAfterGiveAway: number; wallets: Wallet[]; recentSpends: Spend[]; activeCashTaken: CashTaken[]; pendingLoans: Loan[]; savings: number };

const money = (value = 0) => new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR", maximumFractionDigits: 0 }).format(value);

export default function Home() {
  const [section, setSection] = useState("Overview");
  const [dashboard, setDashboard] = useState<Dashboard | null>(null);
  const [history, setHistory] = useState<Record<string, unknown>[]>([]);
  const [notice, setNotice] = useState("");
  const [actionAmount, setActionAmount] = useState("");
  const [actionDate, setActionDate] = useState(new Date().toISOString().slice(0, 10));
  const [actionVia, setActionVia] = useState("Cash");
  const [actionMessage, setActionMessage] = useState("");
  const [dateFrom, setDateFrom] = useState("");
  const [dateTo, setDateTo] = useState("");
  const [cycles, setCycles] = useState<{ id: number; startedOn: string; isActive: boolean }[]>([]);
  const [cycleFilter, setCycleFilter] = useState("");
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [darkMode, setDarkMode] = useState(false);
  const [mobileMore, setMobileMore] = useState(false);
  const [quickAdd, setQuickAdd] = useState(false);

  const refresh = useCallback(async () => {
    try {
      const response = await fetch(`${API}/api/dashboard`, { cache: "no-store" });
      if (!response.ok) throw new Error("API unavailable");
      setDashboard(await response.json());
    } catch { setDashboard(null); }
    finally { setLoading(false); }
  }, []);

  useEffect(() => { void refresh(); }, [refresh]);

  const endpoint = useMemo(() => ({ Salary: "/api/salary", "Give-away": "/api/giveaways", "Balance ledger": cycleFilter ? `/api/ledger/${cycleFilter}` : dashboard?.cycleId ? `/api/ledger/${dashboard.cycleId}` : "", Returns: "/api/returns", Deposits: "/api/deposits", Transactions: "/api/transactions", "Cash taken": "/api/cash-taken", Spends: "/api/spends", "Spends other": "/api/spends-other", "Loan tracker": "/api/loans", Savings: "/api/savings" }[section] ?? ""), [section, dashboard?.cycleId, cycleFilter]);

  useEffect(() => {
    if (!endpoint || section === "Overview") { setHistory([]); return; }
    const cycleScoped = !["Returns", "Loan tracker", "Savings"].includes(section);
    const query = cycleScoped && cycleFilter ? `${endpoint.includes("?") ? "&" : "?"}cycleId=${cycleFilter}` : "";
    fetch(`${API}${endpoint}${query}`, { cache: "no-store" }).then(async response => {
      if (!response.ok) return [];
      const body = await response.json();
      return Array.isArray(body) ? body : body.entries ?? [];
    }).then(setHistory).catch(() => setHistory([]));
  }, [endpoint, section, cycleFilter]);

  useEffect(() => { fetch(`${API}/api/cycles`).then(response => response.ok ? response.json() : []).then(setCycles).catch(() => setCycles([])); }, []);

  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault(); setSaving(true); setNotice("");
    const formElement = event.currentTarget;
    const form = new FormData(formElement);
    const values = Object.fromEntries(form.entries());
    const date = String(values.date || new Date().toISOString().slice(0, 10));
    let route = ""; let payload: Record<string, unknown> = { date };
    if (section === "Salary") { route = "/api/salary"; payload = { ...payload, amount: Number(values.amount), type: values.type }; }
    if (section === "Give-away") { route = "/api/giveaways"; payload = { ...payload, amount: Number(values.amount) }; }
    if (section === "Deposits") { route = "/api/deposits"; payload = { ...payload, amount: Number(values.amount), toUpi: Number(values.toUpi), toUpiLight: Number(values.toUpiLight) }; }
    if (section === "Transactions") { route = "/api/transactions"; payload = { ...payload, amount: Number(values.amount), person: values.person, direction: values.direction, note: values.note }; }
    if (section === "Cash taken") { route = "/api/cash-taken"; payload = { ...payload, amount: Number(values.amount) }; }
    if (section === "Spends") { route = "/api/spends"; payload = { ...payload, item: values.item, qty: Number(values.qty), amount: Number(values.amount), method: values.method, cashTakenId: values.cashTakenId || null }; }
    if (section === "Spends other") { route = "/api/spends-other"; payload = { ...payload, item: values.item, amount: Number(values.amount), person: values.person, accountType: values.accountType }; }
    if (section === "Loan tracker") { route = "/api/loans"; payload = { ...payload, amount: Number(values.amount), person: values.person, type: values.type }; }
    try {
      const response = await fetch(`${API}${route}`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(payload) });
      if (!response.ok) throw new Error(await response.text());
      setNotice("Saved successfully."); formElement.reset(); await refresh();
      if (section === "Salary") fetch(`${API}/api/cycles`).then(result => result.ok ? result.json() : []).then(setCycles).catch(() => setCycles([]));
      const listResponse = endpoint ? await fetch(`${API}${endpoint}`, { cache: "no-store" }) : null;
      if (listResponse?.ok) { const body = await listResponse.json(); setHistory(Array.isArray(body) ? body : body.entries ?? []); }
    } catch (error) { setNotice(error instanceof Error ? error.message : "Could not save entry."); }
    finally { setSaving(false); }
  }

  async function postAction(route: string, payload: Record<string, unknown>, success: string) {
    setActionMessage("");
    const response = await fetch(`${API}${route}`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(payload) });
    if (!response.ok) { setActionMessage(await response.text()); return; }
    setActionMessage(success);
    setActionAmount("");
    await refresh();
    if (endpoint) {
      const listResponse = await fetch(`${API}${endpoint}`, { cache: "no-store" });
      if (listResponse.ok) { const body = await listResponse.json(); setHistory(Array.isArray(body) ? body : body.entries ?? []); }
    }
  }

  const visibleHistory = history.filter(row => {
    const dateField = String(row.date ?? row.startedOn ?? "").slice(0, 10);
    return (!dateFrom || dateField >= dateFrom) && (!dateTo || dateField <= dateTo);
  });

  const formSections = ["Salary", "Give-away", "Deposits", "Transactions", "Cash taken", "Spends", "Spends other", "Loan tracker"];
  return <main className={`shell ${darkMode ? "theme-dark" : ""}`}>
    <aside className="sidebar">
      <a className="brand" href="#home"><span className="brand-mark">m</span><span>moneyflow<small>PERSONAL FINANCE</small></span></a>
      <div className="nav-label">WORKSPACE</div>
      <nav>{sections.map((item, index) => <button key={item} className={`nav-item ${section === item ? "selected" : ""}`} onClick={() => setSection(item)}><span className="nav-icon">{["◫", "↗", "⌂", "≋", "↙", "▤", "⇄", "▣", "⌁", "↗", "♧", "◉"][index]}</span>{item}{item === "Overview" && <span className="nav-live" />}</button>)}</nav>
      <div className="sidebar-bottom"><div className="sync-dot" /> Private workspace <span>Local data</span></div>
    </aside>
    <section className="content">
      <header className="topbar"><div><div className="eyebrow">YOUR MONEY, IN FLOW</div><h1>{section === "Overview" ? "Good to see you" : section}</h1></div><div className="header-right"><span className="cycle-chip"><i /> {dashboard?.cycleId ? `Cycle ${dashboard.cycleId}` : "Starting up"}</span><div className="avatar">Y</div></div></header>
      {section === "Overview" ? <>
        {!dashboard && !loading && <div className="api-warning">The API is not connected yet. Start PostgreSQL and the .NET API to see live balances.</div>}
        <div className="welcome-row"><div><h2>Your money at a glance.</h2><p>A clear picture of what came in, what went out, and what’s left.</p></div><button className="primary-button" onClick={() => setSection("Salary")}><span>＋</span> Add salary</button></div>
        <div className="top-cards">
          <article className="panel balance-panel"><div className="panel-head"><span className="card-label">BALANCE AFTER GIVE-AWAY</span><span className="mini-icon purple">◈</span></div><div className="big-amount">{loading ? "—" : money(dashboard?.balanceAfterGiveAway)}</div><div className="subtle">Salary less all give-away entries this cycle</div><div className="card-foot"><span className="pulse" /> LIVE CYCLE BALANCE</div></article>
          <article className="panel salary-panel"><div className="panel-head"><span className="card-label">LATEST SALARY</span><span className="mini-icon green">↗</span></div><div className="big-amount">{money(dashboard?.latestSalary?.amount)}</div><div className="subtle">{dashboard?.latestSalary ? `Received ${new Date(`${dashboard.latestSalary.date}T00:00:00`).toLocaleDateString("en-IN", { day: "numeric", month: "long", year: "numeric" })} · ${dashboard.latestSalary.type}` : "Add your first salary entry"}</div><button className="text-button" onClick={() => setSection("Salary")}>View salary history <span>→</span></button></article>
          <article className="panel savings-panel"><div className="panel-head"><span className="card-label">ALL-TIME SAVINGS</span><span className="mini-icon amber">◉</span></div><div className="big-amount">{money(dashboard?.savings)}</div><div className="subtle">Grows with every cycle-end sweep</div><button className="text-button" onClick={() => setSection("Savings")}>View savings history <span>→</span></button></article>
        </div>
        <div className="section-heading"><div><h2>Your wallets</h2><p>Live totals for this cycle</p></div><span className="live-tag"><i /> UP TO DATE</span></div>
        <div className="wallet-grid">{["Cash", "UPI", "UPILight"].map((kind, index) => { const wallet = dashboard?.wallets?.find(x => x.wallet === kind); return <article className={`panel wallet-card wallet-${index}`} key={kind}><div className="wallet-top"><span className="wallet-symbol">{["₹", "⌁", "ϟ"][index]}</span><span className="wallet-name">{kind === "UPILight" ? "UPI Light" : kind}</span><span className="wallet-menu">···</span></div><div className="wallet-left-label">LEFT TO SPEND</div><div className="wallet-left">{money(wallet?.left)}</div><div className="wallet-stats"><div><span>Total</span><b>{money(wallet?.total)}</b></div><div><span>Spent</span><b>{money(wallet?.spent)}</b></div></div><div className="progress"><i style={{ width: `${wallet?.total ? Math.min(100, Math.max(0, wallet.spent / wallet.total * 100)) : 0}%` }} /></div></article>; })}</div>
        <div className="lower-grid"><article className="panel list-panel"><div className="list-head"><div><h2>Recent spends</h2><p>Your latest everyday spending</p></div><button className="text-button" onClick={() => setSection("Spends")}>View all <span>→</span></button></div>{dashboard?.recentSpends?.length ? dashboard.recentSpends.slice(0, 4).map((spend, i) => <div className="spend-row" key={`${spend.date}-${i}`}><div className={`spend-icon spend-${i % 3}`}>{["◌", "▦", "⌂"][i % 3]}</div><div className="spend-info"><b>{spend.item}</b><span>{spend.method} · {new Date(`${spend.date}T00:00:00`).toLocaleDateString("en-IN", { day: "numeric", month: "short" })}</span></div><strong>−{money(spend.amount)}</strong></div>) : <div className="empty-state">Your recent spends will show here.</div>}</article>
          <article className="panel list-panel cash-panel"><div className="list-head"><div><h2>Cash taken</h2><p>Active withdrawals with money left</p></div><button className="text-button" onClick={() => setSection("Cash taken")}>View all <span>→</span></button></div>{dashboard?.activeCashTaken?.length ? dashboard.activeCashTaken.slice(0, 4).map(item => <div className="taken-row" key={item.id}><div><b>{item.id}</b><span>{new Date(`${item.date}T00:00:00`).toLocaleDateString("en-IN", { day: "numeric", month: "short" })}</span></div><div className="taken-balance"><span>LEFT</span><strong>{money(item.left)}</strong></div></div>) : <div className="empty-state">No active cash taken IDs yet.</div>}</article></div>
        {(dashboard?.pendingLoans?.length ?? 0) > 0 && <article className="panel loan-notice"><div className="loan-mark">↗</div><div><b>{dashboard?.pendingLoans.length} pending loan{dashboard?.pendingLoans.length === 1 ? "" : "s"}</b><p>Keep track of repayments you’re expecting.</p></div><button className="text-button" onClick={() => setSection("Loan tracker")}>Open tracker →</button></article>}
      </> : <>
        <div className="history-layout"><div className="panel entry-panel"><div className="form-title"><span className="form-icon">＋</span><div><h2>{formSections.includes(section) ? `Add ${section.toLowerCase()}` : `Explore ${section.toLowerCase()}`}</h2><p>Entries are saved to your current money flow.</p></div></div>
          {formSections.includes(section) ? <form onSubmit={submit} className="entry-form"><label>Date<input type="date" name="date" defaultValue={new Date().toISOString().slice(0, 10)} required /></label>
            {["Salary", "Give-away", "Deposits", "Cash taken", "Spends", "Spends other", "Loan tracker"].includes(section) && <label>Amount<input type="number" name="amount" min="0.01" step="0.01" placeholder="0.00" required /></label>}
            {section === "Salary" && <label>Salary received via<select name="type"><option value="Bank">Bank</option><option value="Cash">Cash</option></select></label>}
            {section === "Deposits" && <><label>→ UPI<input type="number" name="toUpi" min="0" step="0.01" defaultValue="0" required /></label><label>→ UPI Light<input type="number" name="toUpiLight" min="0" step="0.01" defaultValue="0" required /></label><p className="form-hint">The split must fit within the total deposit. The remainder stays out of the UPI wallets.</p></>}
            {section === "Transactions" && <><label>Amount<input type="number" name="amount" min="0.01" step="0.01" required /></label><label>Person<input name="person" placeholder="Who exchanged with you?" required /></label><label>Direction<select name="direction"><option value="CashToUPI">Cash → UPI</option><option value="UPIToCash">UPI → Cash</option></select></label><label>Reason<input name="note" placeholder="Why did you make this exchange?" required /></label></>}
            {section === "Spends" && <><label>Item<input name="item" placeholder="What did you buy?" required /></label><label>Quantity<input type="number" name="qty" min="0.001" step="0.001" defaultValue="1" required /></label><label>Payment method<select name="method"><option value="Cash">Cash</option><option value="UPI">UPI</option><option value="UPILight">UPI Light</option></select></label><label>Cash Taken ID<select name="cashTakenId"><option value="">Select an active ID</option>{dashboard?.activeCashTaken.map(x => <option key={x.id} value={x.id}>{x.id} · {money(x.left)} left</option>)}</select></label><p className="form-hint">Choose a Cash Taken ID for cash spends. Amount is entered directly and is not multiplied by quantity.</p></>}
            {section === "Spends other" && <><label>Item<input name="item" required /></label><label>Person<input name="person" required /></label><label>Paid from<select name="accountType"><option value="Cash">Cash</option><option value="UPI">UPI</option><option value="UPILight">UPI Light</option></select></label></>}
            {section === "Loan tracker" && <><label>Person<input name="person" required /></label><label>Transaction type<select name="type"><option value="Cash">Cash</option><option value="UPI">UPI</option></select></label></>}
            <button className="primary-button submit-button" disabled={saving}>{saving ? "Saving…" : "Save entry"}<span>→</span></button>{notice && <div className={notice.startsWith("Saved") ? "success-message" : "error-message"}>{notice}</div>}
          </form> : <p className="empty-state">This view is available from the API history. Add or review entries in the dedicated sections.</p>}
        </div><div className="panel history-panel"><div className="list-head"><div><h2>History</h2><p>{visibleHistory.length} entries</p></div></div><div className="history-filters">{!['Returns', 'Loan tracker', 'Savings'].includes(section) && <select aria-label="Filter by cycle" value={cycleFilter} onChange={event => setCycleFilter(event.target.value)}><option value="">All cycles</option>{cycles.map(cycle => <option key={cycle.id} value={cycle.id}>Cycle {cycle.id} · {cycle.startedOn}</option>)}</select>}<input aria-label="From date" type="date" value={dateFrom} onChange={event => setDateFrom(event.target.value)} /><input aria-label="To date" type="date" value={dateTo} onChange={event => setDateTo(event.target.value)} /></div>{actionMessage && <div className={actionMessage.startsWith("Saved") || actionMessage.startsWith("Marked") ? "success-message" : "error-message"}>{actionMessage}</div>}{visibleHistory.length ? <div className="table-wrap"><table><thead><tr>{Object.keys(visibleHistory[0]).filter(key => !["cycle", "returns", "spends", "repayments", "otherSpend"].includes(key)).slice(0, 5).map(key => <th key={key}>{key.replace(/([A-Z])/g, " $1")}</th>)}{["Spends other", "Loan tracker"].includes(section) && <th>Actions</th>}</tr></thead><tbody>{visibleHistory.map((row, index) => <tr key={String(row.id ?? index)}>{Object.entries(row).filter(([key]) => !["cycle", "returns", "spends", "repayments", "otherSpend"].includes(key)).slice(0, 5).map(([key, value]) => <td key={key}>{typeof value === "object" ? "—" : String(value)}</td>)}{section === "Spends other" && <td>{row.status === "Pending" ? <div className="row-actions"><form onSubmit={event => { event.preventDefault(); void postAction(`/api/spends-other/${row.id}/returns`, { date: actionDate, amount: Number(actionAmount), via: actionVia }, "Saved return."); }}><input aria-label="Return date" type="date" value={actionDate} onChange={event => setActionDate(event.target.value)} required /><input aria-label="Return amount" type="number" min="0.01" step="0.01" placeholder="Return amount" value={actionAmount} onChange={event => setActionAmount(event.target.value)} required /><select aria-label="Return method" value={actionVia} onChange={event => setActionVia(event.target.value)}><option>Cash</option><option>UPI</option></select><button className="mini-action">Add return</button></form><button className="mini-action quiet" onClick={() => void fetch(`${API}/api/spends-other/${row.id}/not-returned`, { method: "PATCH" }).then(async response => { if (!response.ok) setActionMessage(await response.text()); else { setActionMessage("Marked not returned."); await refresh(); const result = await fetch(`${API}${endpoint}`); setHistory(await result.json()); } })}>Mark not returned</button></div> : String(row.status)}</td>}{section === "Loan tracker" && <td>{row.status === "Pending" ? <form className="row-actions" onSubmit={event => { event.preventDefault(); void postAction(`/api/loans/${row.id}/repayments`, { date: actionDate, amount: Number(actionAmount) }, "Saved repayment."); }}><input aria-label="Repayment date" type="date" value={actionDate} onChange={event => setActionDate(event.target.value)} required /><input aria-label="Repayment amount" type="number" min="0.01" step="0.01" placeholder="Repayment amount" value={actionAmount} onChange={event => setActionAmount(event.target.value)} required /><button className="mini-action">Add repayment</button></form> : String(row.status)}</td>}</tr>)}</tbody></table></div> : <div className="empty-state">No entries to display yet.</div>}</div></div>
      </>}
      <footer>Money Flow <span>Made for how your money actually moves.</span></footer>
    </section>
  </main>;
}
