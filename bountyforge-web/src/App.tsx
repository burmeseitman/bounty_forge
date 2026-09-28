/* eslint-disable react/set-state-in-effect -- effects intentionally synchronize API and SignalR state */
import { useCallback, useEffect, useMemo, useState } from 'react'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { Activity, AlertTriangle, Banknote, Bell, Bot, BriefcaseBusiness, Check, ChevronLeft, ChevronRight, CircleDollarSign, Command, Copy, Database, ExternalLink, Filter, Gauge, GitBranch, LayoutDashboard, ListFilter, Menu, Plus, Radio, RefreshCw, Search, Settings, ShieldCheck, SlidersHorizontal, Sparkles, Trash2, Trophy, WalletCards, X } from 'lucide-react'

type Analysis = { skillFitScore: number; skillFitReasonsJson: string; skillGapsJson: string; aiAssistPercent: number; aiAssistLevel: string; minimumHours: number; likelyHours: number; maximumHours: number; riskLevel: string; riskEvidenceJson: string; opportunityScore: number; estimatedExpectedValueUsd?: number; estimatedExpectedValuePerHourUsd?: number; estimatedCompletionLikelihood: number }
type Opportunity = { id: string; provider: string; title: string; description: string; sourceUrl?: string; organization?: string; rewardAmount?: number; rewardCurrency: string; estimatedUsdValue?: number; paymentType: string; paymentNetwork?: string; kycStatus: string; kycEvidence: string; deadlineUtc?: string; status: string; requiredSkillsJson: string; analysis?: Analysis; evidence: Array<{ id: string; evidenceType: string; extractedText: string; confidence: string }> }
type Dashboard = { openOpportunities: number; highFitCandidates: number; potentialRewardsUsd: number; estimatedExpectedValueUsd: number; inProgress: number; submitted: number; won: number; actualPaidUsd: number; actualHours: number; effectiveEarningsPerHour: number; successRate: number }
type WorkItem = { id: string; status: string; workingDirectory?: string; actualHours?: number; submissionUrl?: string; codingAgentPrompt: string; opportunity: Opportunity; payment?: { status: string; usdValueAtPayment?: number } }
type CancelWorkResult = { repositoryDeleted: boolean; message: string }
type Provider = { name: string; status: string; lastSuccessfulScanUtc?: string; lastError?: string; requestsToday: number; rateLimitRemaining?: number }
type SystemInfo = { api: string; database: string; signalR: string; aiPrompt?: { status: string; model: string }; providers: Provider[]; recentEvents: ActivityEvent[] }
type ActivityEvent = { type: string; message: string; opportunityId?: string; createdAtUtc?: string }
type Page = 'Dashboard' | 'Opportunities' | 'Candidates' | 'My Work' | 'Submitted' | 'Payments' | 'Sources' | 'Settings' | 'System'

const API = import.meta.env.VITE_API_URL ?? ''
const jsonHeaders = { 'Content-Type': 'application/json' }
const money = (value?: number) => new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 0 }).format(value ?? 0)
const parse = (value?: string): string[] => { try { return JSON.parse(value ?? '[]') } catch { return [] } }
const nice = (value?: string) => (value ?? 'UNKNOWN').replaceAll('_', ' ')
const PAGE_SIZES = [10, 20, 50]

async function api<T>(path: string, options?: RequestInit): Promise<T> {
  const response = await fetch(`${API}${path}`, options)
  if (!response.ok) { const data = await response.json().catch(() => null); throw new Error(data?.message ?? `Request failed (${response.status})`) }
  return response.status === 204 ? undefined as T : response.json()
}

function Badge({ value, kind = 'neutral' }: { value: string; kind?: 'good' | 'warn' | 'bad' | 'neutral' | 'cyan' }) {
  const colors = { good: 'border-emerald-400/20 bg-emerald-400/10 text-emerald-300', warn: 'border-amber-400/20 bg-amber-400/10 text-amber-300', bad: 'border-rose-400/20 bg-rose-400/10 text-rose-300', neutral: 'border-slate-700 bg-slate-800/80 text-slate-300', cyan: 'border-cyan-400/20 bg-cyan-400/10 text-cyan-300' }
  return <span className={`inline-flex items-center rounded-md border px-2 py-1 text-[10px] font-bold tracking-wider ${colors[kind]}`}>{nice(value)}</span>
}

function usePagination<T>(items: T[], initialPageSize = PAGE_SIZES[0]) {
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(initialPageSize)
  const totalPages = Math.max(1, Math.ceil(items.length / pageSize))
  const currentPage = Math.min(page, totalPages)

  useEffect(() => { if (page !== currentPage) setPage(currentPage) }, [currentPage, page])

  const pageItems = useMemo(() => items.slice((currentPage - 1) * pageSize, currentPage * pageSize), [items, currentPage, pageSize])
  const changePageSize = (value: number) => { setPageSize(value); setPage(1) }

  return { page: currentPage, pageSize, pageItems, totalPages, setPage, setPageSize: changePageSize, resetPage: () => setPage(1) }
}

function Pagination({ page, pageSize, totalItems, totalPages, onPageChange, onPageSizeChange, itemLabel = 'items' }: { page: number; pageSize: number; totalItems: number; totalPages: number; onPageChange: (page: number) => void; onPageSizeChange: (pageSize: number) => void; itemLabel?: string }) {
  const first = totalItems === 0 ? 0 : (page - 1) * pageSize + 1
  const last = Math.min(page * pageSize, totalItems)
  return <div className="flex flex-col gap-3 border-t border-white/[.06] px-5 py-4 text-xs text-slate-500 sm:flex-row sm:items-center sm:justify-between">
    <span>Showing {first}–{last} of {totalItems} {itemLabel}</span>
    <div className="flex flex-wrap items-center gap-2">
      <label className="flex items-center gap-2"><span className="sr-only sm:not-sr-only">Rows per page</span><select aria-label="Rows per page" className="rounded-lg border border-white/[.08] bg-[#111823] px-2 py-1.5 text-slate-300" value={pageSize} onChange={e=>onPageSizeChange(Number(e.target.value))}>{PAGE_SIZES.map(size=><option key={size} value={size}>{size}</option>)}</select></label>
      <button type="button" aria-label="Previous page" disabled={page === 1} onClick={()=>onPageChange(page - 1)} className="rounded-lg border border-white/[.08] p-1.5 text-slate-300 hover:bg-white/[.05] disabled:cursor-not-allowed disabled:opacity-30"><ChevronLeft size={15}/></button>
      <span className="min-w-20 text-center text-slate-400">Page {page} of {totalPages}</span>
      <button type="button" aria-label="Next page" disabled={page === totalPages} onClick={()=>onPageChange(page + 1)} className="rounded-lg border border-white/[.08] p-1.5 text-slate-300 hover:bg-white/[.05] disabled:cursor-not-allowed disabled:opacity-30"><ChevronRight size={15}/></button>
    </div>
  </div>
}
const kycKind = (v: string): 'good' | 'warn' | 'bad' => v === 'NO_KYC_CONFIRMED' ? 'good' : v === 'UNKNOWN' ? 'warn' : 'bad'
const riskKind = (v?: string): 'good' | 'warn' | 'bad' => v === 'LOW' ? 'good' : v === 'MEDIUM' || v === 'UNKNOWN' ? 'warn' : 'bad'

function App() {
  const [page, setPage] = useState<Page>('Dashboard')
  const [dashboard, setDashboard] = useState<Dashboard | null>(null)
  const [opportunities, setOpportunities] = useState<Opportunity[]>([])
  const [workItems, setWorkItems] = useState<WorkItem[]>([])
  const [system, setSystem] = useState<SystemInfo | null>(null)
  const [events, setEvents] = useState<ActivityEvent[]>([])
  const [selected, setSelected] = useState<Opportunity | null>(null)
  const [importing, setImporting] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [mobileNav, setMobileNav] = useState(false)

  const load = useCallback(async () => {
    try {
      const [d, o, w, s] = await Promise.all([api<Dashboard>('/api/dashboard'), api<Opportunity[]>('/api/opportunities'), api<WorkItem[]>('/api/work-items'), api<SystemInfo>('/api/system')])
      setDashboard(d); setOpportunities(o); setWorkItems(w); setSystem(s); setEvents(s.recentEvents ?? []); setError(null)
    } catch (e) { setError(e instanceof Error ? e.message : 'Could not connect to the API') }
  }, [])

  useEffect(() => { void load() }, [load])
  useEffect(() => {
    const context = selected?.title ?? page
    document.title = `${context} · BountyForge`
  }, [page, selected])
  useEffect(() => {
    const connection = new HubConnectionBuilder().withUrl(`${API}/hubs/activity`).withAutomaticReconnect().configureLogging(LogLevel.Warning).build()
    connection.on('activity', (event: ActivityEvent) => { setEvents(current => [event, ...current].slice(0, 30)); void load() })
    void connection.start().catch(() => undefined)
    return () => { void connection.stop() }
  }, [load])

  const scan = async () => { setBusy(true); try { await api('/api/providers/scan', { method: 'POST' }); await load() } catch (e) { setError((e as Error).message) } finally { setBusy(false) } }
  const startWork = async (id: string) => { setBusy(true); try { await api(`/api/opportunities/${id}/start`, { method: 'POST' }); setSelected(null); setPage('My Work'); await load() } catch (e) { setError((e as Error).message) } finally { setBusy(false) } }
  const regeneratePrompt = async (id: string) => { setBusy(true); try { await api(`/api/work-items/${id}/prompt/regenerate`, { method: 'POST' }); await load() } catch (e) { setError((e as Error).message) } finally { setBusy(false) } }
  const cancelWork = async (work: WorkItem) => {
    const repositoryWarning = work.workingDirectory
      ? 'Its managed repository clone and all uncommitted files inside it will also be permanently deleted.'
      : 'No managed repository clone is attached to this work item.'
    if (!window.confirm(`Cancel “${work.opportunity.title}”?\n\n${repositoryWarning}\n\nThis removes the local work record and cannot be undone.`)) return
    setBusy(true); setNotice(null)
    try {
      const result = await api<CancelWorkResult>(`/api/work-items/${work.id}`, { method: 'DELETE' })
      setNotice(result.repositoryDeleted ? 'Work cancelled and the managed repository clone was deleted.' : `Work cancelled. ${result.message}`)
      await load()
    } catch (e) { setError((e as Error).message) } finally { setBusy(false) }
  }
  const navigation: Array<[Page, typeof Activity]> = [['Dashboard', LayoutDashboard], ['Opportunities', ListFilter], ['Candidates', Sparkles], ['My Work', BriefcaseBusiness], ['Submitted', Trophy], ['Payments', WalletCards], ['Sources', Radio], ['Settings', Settings], ['System', Activity]]
  const candidates = opportunities.filter(o => o.status === 'CANDIDATE')

  return <div className="min-h-screen bg-[#070a0f] text-slate-100">
    <div className="pointer-events-none fixed inset-0 bg-[radial-gradient(circle_at_70%_-20%,rgba(15,190,180,.08),transparent_35%),radial-gradient(circle_at_15%_90%,rgba(22,104,255,.06),transparent_28%)]" />
    <aside className={`fixed inset-y-0 left-0 z-40 w-64 border-r border-white/[.06] bg-[#0b0f16]/95 backdrop-blur-xl transition-transform lg:translate-x-0 ${mobileNav ? 'translate-x-0' : '-translate-x-full'}`}>
      <div className="flex h-20 items-center gap-3 border-b border-white/[.06] px-6"><div className="grid size-9 place-items-center rounded-xl bg-gradient-to-br from-cyan-300 to-emerald-400 text-slate-950 shadow-[0_0_28px_rgba(34,211,238,.15)]"><Command size={20}/></div><div><div className="font-black tracking-tight">BOUNTY<span className="text-cyan-300">FORGE</span></div><div className="text-[9px] font-semibold tracking-[.23em] text-slate-500">CRYPTO WORK INTEL</div></div><button className="ml-auto lg:hidden" onClick={() => setMobileNav(false)}><X size={18}/></button></div>
      <nav className="space-y-1 p-3">{navigation.map(([name, Icon]) => <button key={name} onClick={() => { setPage(name); setMobileNav(false) }} className={`group flex w-full items-center gap-3 rounded-lg px-3 py-2.5 text-sm transition ${page === name ? 'bg-cyan-300/10 text-cyan-200 ring-1 ring-cyan-300/10' : 'text-slate-500 hover:bg-white/[.03] hover:text-slate-200'}`}><Icon size={17}/><span>{name}</span>{name === 'Candidates' && candidates.length > 0 && <span className="ml-auto rounded bg-cyan-300/15 px-1.5 text-[10px] text-cyan-300">{candidates.length}</span>}</button>)}</nav>
      <div className="absolute inset-x-3 bottom-4 rounded-xl border border-white/[.06] bg-white/[.025] p-4"><div className="mb-2 flex items-center gap-2 text-xs text-slate-400"><ShieldCheck size={15} className="text-emerald-400"/>Human approval boundary</div><p className="text-[10px] leading-relaxed text-slate-600">BountyForge prepares work. You submit, connect wallets, and authorize every external action.</p></div>
    </aside>
    <main className="relative lg:pl-64">
      <header className="sticky top-0 z-30 flex h-16 items-center border-b border-white/[.06] bg-[#070a0f]/80 px-4 backdrop-blur-xl sm:px-7"><button className="mr-3 lg:hidden" onClick={() => setMobileNav(true)}><Menu/></button><div><h1 className="text-sm font-bold">{page}</h1><p className="hidden text-[10px] text-slate-600 sm:block">Find crypto work. Evaluate it. Complete it. Get paid.</p></div><div className="ml-auto flex items-center gap-2"><div className="hidden items-center gap-2 rounded-lg border border-emerald-400/10 bg-emerald-400/[.06] px-3 py-1.5 text-[10px] font-bold tracking-widest text-emerald-300 sm:flex"><span className="size-1.5 animate-pulse rounded-full bg-emerald-400"/>LIVE</div><button className="rounded-lg border border-white/[.07] p-2 text-slate-500 hover:text-white"><Bell size={16}/></button><button onClick={() => setImporting(true)} className="flex items-center gap-2 rounded-lg bg-cyan-300 px-3 py-2 text-xs font-bold text-slate-950 hover:bg-cyan-200"><Plus size={15}/> Import</button></div></header>
      <div className="mx-auto max-w-[1500px] p-4 sm:p-7">
        {error && <div className="mb-5 flex items-center gap-3 rounded-xl border border-rose-400/20 bg-rose-400/10 p-3 text-sm text-rose-200"><AlertTriangle size={17}/>{error}<button className="ml-auto" onClick={() => setError(null)}><X size={16}/></button></div>}
        {notice && <div className="mb-5 flex items-center gap-3 rounded-xl border border-emerald-400/20 bg-emerald-400/10 p-3 text-sm text-emerald-200"><ShieldCheck size={17}/>{notice}<button className="ml-auto" onClick={() => setNotice(null)}><X size={16}/></button></div>}
        {page === 'Dashboard' && <DashboardView data={dashboard} opportunities={candidates} events={events} onSelect={setSelected} onScan={scan} busy={busy}/>} 
        {(page === 'Opportunities' || page === 'Candidates') && <OpportunitiesView key={page} items={page === 'Candidates' ? candidates : opportunities} onSelect={setSelected}/>}
        {(page === 'My Work' || page === 'Submitted') && <WorkView key={page} items={workItems.filter(w => page === 'My Work' ? true : ['SUBMITTED','WON','PAID','LOST'].includes(w.status))} onRegeneratePrompt={regeneratePrompt} onCancelWork={cancelWork} busy={busy}/>}
        {page === 'Payments' && <PaymentsView items={workItems}/>} 
        {page === 'Sources' && <SourcesView providers={system?.providers ?? []} onScan={scan} busy={busy}/>} 
        {page === 'Settings' && <SettingsView/>} 
        {page === 'System' && <SystemView system={system}/>} 
      </div>
    </main>
    {selected && <OpportunityDetail item={selected} busy={busy} onClose={() => setSelected(null)} onStart={startWork}/>} 
    {importing && <ImportModal onClose={() => setImporting(false)} onImported={async () => { setImporting(false); await load() }} onError={setError}/>} 
  </div>
}

function DashboardView({ data, opportunities, events, onSelect, onScan, busy }: { data: Dashboard | null; opportunities: Opportunity[]; events: ActivityEvent[]; onSelect: (o: Opportunity) => void; onScan: () => void; busy: boolean }) {
  const metrics = [['Actual earnings', money(data?.actualPaidUsd), 'Verified paid crypto only', CircleDollarSign, 'text-emerald-300'], ['Potential rewards', money(data?.potentialRewardsUsd), 'Not actual income', Banknote, 'text-amber-300'], ['Estimated EV', money(data?.estimatedExpectedValueUsd), 'Heuristic estimate', Gauge, 'text-cyan-300'], ['High-fit candidates', String(data?.highFitCandidates ?? 0), `${data?.openOpportunities ?? 0} open opportunities`, Sparkles, 'text-violet-300']] as const
  return <div className="space-y-6"><div className="flex flex-col justify-between gap-4 md:flex-row md:items-end"><div><p className="mb-2 text-[10px] font-bold tracking-[.22em] text-cyan-400">OPPORTUNITY COMMAND CENTER</p><h2 className="text-2xl font-black tracking-tight sm:text-3xl">Work worth your time.</h2><p className="mt-2 max-w-xl text-sm text-slate-500">Deterministic ranking for software, AI, API, and security bounties—optimized for expected return on human effort.</p></div><button disabled={busy} onClick={onScan} className="flex items-center justify-center gap-2 rounded-lg border border-white/[.08] bg-white/[.03] px-4 py-2.5 text-xs font-semibold hover:bg-white/[.06] disabled:opacity-50"><RefreshCw size={15} className={busy ? 'animate-spin' : ''}/>Scan real sources</button></div><div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">{metrics.map(([label,value,hint,Icon,color]) => <div key={label} className="rounded-xl border border-white/[.06] bg-[#0d121a]/90 p-5"><div className="mb-5 flex items-center justify-between text-xs text-slate-500"><span>{label}</span><Icon size={17} className={color}/></div><div className={`text-2xl font-black tracking-tight ${color}`}>{value}</div><div className="mt-1 text-[10px] text-slate-600">{hint}</div></div>)}</div><div className="grid gap-5 xl:grid-cols-[1fr_340px]"><section className="overflow-hidden rounded-xl border border-white/[.06] bg-[#0d121a]/90"><div className="flex items-center justify-between border-b border-white/[.06] px-5 py-4"><div><h3 className="text-sm font-bold">Top candidates</h3><p className="text-[10px] text-slate-600">Ranked by fit, expected value, payment quality, and risk</p></div><Sparkles size={17} className="text-cyan-300"/></div><div className="divide-y divide-white/[.05]">{opportunities.slice(0,6).map(o => <OpportunityRow key={o.id} item={o} onClick={() => onSelect(o)}/>)}{opportunities.length === 0 && <Empty text="No candidates yet. Import a bounty or scan GitHub."/>}</div></section><ActivityFeed events={events}/></div></div>
}

function OpportunityRow({ item, onClick }: { item: Opportunity; onClick: () => void }) { const a = item.analysis; return <button onClick={onClick} className="grid w-full gap-3 p-5 text-left transition hover:bg-white/[.025] md:grid-cols-[minmax(220px,1fr)_110px_110px_90px_70px_24px] md:items-center"><div><div className="mb-1 flex items-center gap-2"><span className="text-[10px] font-bold tracking-widest text-slate-600">{item.provider.toUpperCase()}</span><Badge value={item.status} kind="cyan"/></div><h4 className="line-clamp-1 text-sm font-semibold text-slate-100">{item.title}</h4><p className="mt-1 text-[10px] text-slate-600">{item.organization ?? 'Unknown sponsor'}</p></div><div><p className="label">REWARD</p><strong className="text-sm text-emerald-300">{item.rewardAmount ? `${item.rewardAmount.toLocaleString()} ${nice(item.rewardCurrency)}` : 'Unverified'}</strong></div><div><p className="label">KYC</p><Badge value={item.kycStatus} kind={kycKind(item.kycStatus)}/></div><Score label="FIT" value={a?.skillFitScore}/><Score label="SCORE" value={a?.opportunityScore} accent/><ChevronRight size={16} className="hidden text-slate-700 md:block"/></button> }
function Score({ label, value = 0, accent = false }: { label: string; value?: number; accent?: boolean }) { return <div><p className="label">{label}</p><div className={`text-sm font-black ${accent ? 'text-cyan-300' : 'text-slate-200'}`}>{value}<span className="text-[9px] font-normal text-slate-600">{accent ? '/100' : '%'}</span></div></div> }
function ActivityFeed({ events }: { events: ActivityEvent[] }) { return <section className="rounded-xl border border-white/[.06] bg-[#0d121a]/90"><div className="flex items-center gap-2 border-b border-white/[.06] px-5 py-4"><Activity size={16} className="text-emerald-300"/><h3 className="text-sm font-bold">Live analysis</h3></div><div className="max-h-[480px] space-y-4 overflow-auto p-5">{events.slice(0,12).map((e,i) => <div key={`${e.message}-${i}`} className="relative border-l border-slate-800 pl-4 before:absolute before:-left-1 before:top-1 before:size-2 before:rounded-full before:bg-cyan-400"><p className="text-xs leading-relaxed text-slate-300">{e.message}</p><p className="mt-1 text-[9px] uppercase tracking-wider text-slate-700">{nice(e.type)}</p></div>)}{events.length === 0 && <Empty text="Activity will appear here in real time."/>}</div></section> }

function OpportunitiesView({ items, onSelect }: { items: Opportunity[]; onSelect: (o: Opportunity) => void }) {
  const [query,setQuery] = useState(''); const [kyc,setKyc] = useState('ALL'); const [currency,setCurrency] = useState('ALL')
  const filtered = useMemo(() => items.filter(o => (!query || `${o.title} ${o.description}`.toLowerCase().includes(query.toLowerCase())) && (kyc === 'ALL' || (kyc === 'NO_REQUIREMENT_FOUND' ? ['NO_KYC_CONFIRMED','UNKNOWN'].includes(o.kycStatus) : o.kycStatus === kyc)) && (currency === 'ALL' || o.rewardCurrency === currency)), [items,query,kyc,currency])
  const pagination = usePagination(filtered)
  const updateQuery = (value: string) => { setQuery(value); pagination.resetPage() }
  const updateCurrency = (value: string) => { setCurrency(value); pagination.resetPage() }
  const updateKyc = (value: string) => { setKyc(value); pagination.resetPage() }
  return <div className="space-y-5"><div className="flex flex-col gap-3 xl:flex-row"><div className="relative flex-1"><Search size={16} className="absolute left-3 top-3 text-slate-600"/><input value={query} onChange={e=>updateQuery(e.target.value)} placeholder="Search title, sponsor, skills…" className="input pl-10"/></div><select className="select" value={currency} onChange={e=>updateCurrency(e.target.value)}><option value="ALL">All currencies</option><option value="USDC">USDC</option><option value="SOL">SOL</option><option value="USDT">USDT</option></select><select className="select" value={kyc} onChange={e=>updateKyc(e.target.value)}><option value="ALL">All KYC states</option><option value="NO_KYC_CONFIRMED">No KYC confirmed</option><option value="NO_REQUIREMENT_FOUND">No requirement found</option><option value="UNKNOWN">Unknown</option><option value="KYC_REQUIRED">KYC required</option></select><button className="secondary"><SlidersHorizontal size={15}/>More filters</button></div><div className="overflow-hidden rounded-xl border border-white/[.06] bg-[#0d121a]/90"><div className="flex items-center justify-between border-b border-white/[.06] px-5 py-3"><span className="text-xs text-slate-500">{filtered.length} opportunities</span><span className="text-[10px] text-slate-700">UNKNOWN KYC is never treated as confirmed</span></div><div className="divide-y divide-white/[.05]">{pagination.pageItems.map(o=><OpportunityRow key={o.id} item={o} onClick={()=>onSelect(o)}/>)}{filtered.length===0&&<Empty text="No opportunities match these filters."/>}</div><Pagination page={pagination.page} pageSize={pagination.pageSize} totalItems={filtered.length} totalPages={pagination.totalPages} onPageChange={pagination.setPage} onPageSizeChange={pagination.setPageSize} itemLabel="opportunities"/></div></div>
}

function WorkView({ items, onRegeneratePrompt, onCancelWork, busy }: { items: WorkItem[]; onRegeneratePrompt: (id: string) => void; onCancelWork: (work: WorkItem) => void; busy: boolean }) {
  const pagination = usePagination(items)
  return <div className="space-y-4"><div className="grid gap-4 xl:grid-cols-2">
    {pagination.pageItems.map(w=><div key={w.id} className="rounded-xl border border-white/[.06] bg-[#0d121a] p-5">
      <div className="mb-4 flex items-start justify-between"><div><p className="label">{w.opportunity.provider}</p><h3 className="mt-1 font-bold">{w.opportunity.title}</h3></div><Badge value={w.status} kind={w.status==='PAID'?'good':'cyan'}/></div>
      <div className="grid grid-cols-3 gap-3 border-y border-white/[.05] py-4 text-xs"><div><p className="label">REWARD</p>{w.opportunity.rewardAmount ? `${w.opportunity.rewardAmount} ${nice(w.opportunity.rewardCurrency)}` : 'Unknown'}</div><div><p className="label">ACTUAL HOURS</p>{w.actualHours ?? '—'}</div><div><p className="label">PAYMENT</p>{nice(w.payment?.status)}</div></div>
      <CodingAgentPrompt prompt={w.codingAgentPrompt}/>
      <div className="mt-4 flex flex-wrap gap-2"><button disabled={busy} onClick={()=>onRegeneratePrompt(w.id)} className="secondary disabled:opacity-40"><Bot size={15}/>{busy?'Working…':'Regenerate prompt'}</button>{!['SUBMITTED','WON','PAID'].includes(w.status)&&<button disabled={busy} onClick={()=>onCancelWork(w)} className="inline-flex items-center gap-2 rounded-lg border border-rose-400/20 bg-rose-400/10 px-3 py-2 text-xs font-semibold text-rose-300 hover:bg-rose-400/15 disabled:opacity-40"><Trash2 size={15}/>Cancel work</button>}</div>
    </div>)}
    {items.length===0&&<div className="col-span-full"><Empty text="No work items yet. Start from an opportunity detail."/></div>}
  </div><div className="overflow-hidden rounded-xl border border-white/[.06] bg-[#0d121a]"><Pagination page={pagination.page} pageSize={pagination.pageSize} totalItems={items.length} totalPages={pagination.totalPages} onPageChange={pagination.setPage} onPageSizeChange={pagination.setPageSize} itemLabel="work items"/></div></div>
}
function CodingAgentPrompt({ prompt }: { prompt: string }) {
  const [copyStatus, setCopyStatus] = useState<'idle' | 'copied' | 'failed'>('idle')
  const copyPrompt = async () => {
    try { await navigator.clipboard.writeText(prompt); setCopyStatus('copied') }
    catch { setCopyStatus('failed') }
  }
  return <details className="mt-4"><summary className="cursor-pointer text-xs font-semibold text-cyan-300">Coding agent prompt</summary><div className="mt-3 overflow-hidden rounded-lg bg-black/30"><div className="flex items-center justify-between border-b border-white/[.05] px-4 py-2"><span className="text-[10px] text-slate-600">Copy the complete prompt, including its safety notes.</span><button type="button" onClick={()=>void copyPrompt()} className="inline-flex items-center gap-1.5 rounded-md border border-white/[.07] px-2 py-1 text-[10px] font-semibold text-slate-400 hover:bg-white/[.05] hover:text-white" aria-label="Copy coding agent prompt">{copyStatus==='copied'?<Check size={13} className="text-emerald-300"/>:<Copy size={13}/>} {copyStatus==='copied'?'Copied':copyStatus==='failed'?'Copy failed':'Copy'}</button></div><pre className="max-h-72 overflow-auto whitespace-pre-wrap p-4 text-[10px] leading-relaxed text-slate-400">{prompt}</pre></div></details>
}
function PaymentsView({ items }: { items: WorkItem[] }) { const payments=items.filter(x=>x.payment); const pagination=usePagination(payments); return <div className="overflow-hidden rounded-xl border border-white/[.06] bg-[#0d121a]"><div className="p-5"><div className="mb-5 flex items-center gap-2"><WalletCards className="text-emerald-300" size={18}/><h3 className="font-bold">Payment ledger</h3></div>{pagination.pageItems.map(w=><div key={w.id} className="grid gap-3 border-t border-white/[.05] py-4 md:grid-cols-[1fr_150px_150px]"><span className="text-sm">{w.opportunity.title}</span><Badge value={w.payment!.status} kind={w.payment!.status==='PAID'?'good':'warn'}/><strong>{money(w.payment!.usdValueAtPayment)}</strong></div>)}{payments.length===0&&<Empty text="Actual payments will appear here. Potential rewards are never counted as earnings."/>}</div><Pagination page={pagination.page} pageSize={pagination.pageSize} totalItems={payments.length} totalPages={pagination.totalPages} onPageChange={pagination.setPage} onPageSizeChange={pagination.setPageSize} itemLabel="payments"/></div> }
function SourcesView({ providers,onScan,busy }: { providers:Provider[];onScan:()=>void;busy:boolean }) { const pagination=usePagination(providers); return <div className="space-y-5"><div className="flex justify-between"><div><h2 className="text-xl font-bold">Provider health</h2><p className="text-sm text-slate-500">Legitimate structured endpoints only. No CAPTCHA or access-control bypass.</p></div><button className="primary" disabled={busy} onClick={onScan}><RefreshCw size={15} className={busy?'animate-spin':''}/>Scan now</button></div><div className="grid gap-4 lg:grid-cols-2">{pagination.pageItems.map(p=><div key={p.name} className="rounded-xl border border-white/[.06] bg-[#0d121a] p-5"><div className="flex items-center justify-between"><div className="flex items-center gap-3">{p.name==='GitHub'?<GitBranch/>:<Radio/>}<div><h3 className="font-bold">{p.name}</h3><p className="text-[10px] text-slate-600">{p.lastSuccessfulScanUtc?`Last success ${new Date(p.lastSuccessfulScanUtc).toLocaleString()}`:'Not scanned yet'}</p></div></div><Badge value={p.status} kind={p.status==='ONLINE'?'good':p.status==='DEGRADED'?'warn':'neutral'}/></div>{p.lastError&&<p className="mt-4 rounded bg-rose-400/10 p-3 text-xs text-rose-300">{p.lastError}</p>}</div>)}</div><div className="overflow-hidden rounded-xl border border-white/[.06] bg-[#0d121a]"><Pagination page={pagination.page} pageSize={pagination.pageSize} totalItems={providers.length} totalPages={pagination.totalPages} onPageChange={pagination.setPage} onPageSizeChange={pagination.setPageSize} itemLabel="providers"/></div></div> }
function SettingsView() { const [skills,setSkills]=useState<Array<{id:string;skill:string;weight:number}>>([]); useEffect(()=>{void api<Array<{id:string;skill:string;weight:number}>>('/api/settings/skills').then(setSkills)},[]); const save=()=>api('/api/settings/skills',{method:'PUT',headers:jsonHeaders,body:JSON.stringify(skills.map(({skill,weight})=>({skill,weight}))) }); return <div className="max-w-4xl rounded-xl border border-white/[.06] bg-[#0d121a] p-6"><h2 className="font-bold">Skill profile</h2><p className="mb-6 text-sm text-slate-500">Weights drive deterministic fit scoring from 0 to 10.</p><div className="grid gap-4 sm:grid-cols-2">{skills.map((s,i)=><label key={s.id} className="flex items-center gap-3 text-xs"><span className="w-32 truncate text-slate-400">{s.skill}</span><input className="accent-cyan-300" type="range" min="0" max="10" value={s.weight} onChange={e=>setSkills(v=>v.map((x,j)=>j===i?{...x,weight:Number(e.target.value)}:x))}/><strong className="w-5 text-cyan-300">{s.weight}</strong></label>)}</div><button className="primary mt-6" onClick={()=>void save()}>Save profile</button></div> }
function SystemView({system}:{system:SystemInfo|null}) { const services=[['API',system?.api,Activity],['Database',system?.database,Database],['SignalR',system?.signalR,Radio],['AI prompt',system?.aiPrompt?.status,Bot]] as const; return <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-4">{services.map(([n,s,Icon])=><div key={n} className="rounded-xl border border-white/[.06] bg-[#0d121a] p-5"><Icon className="mb-6 text-cyan-300"/><p className="label">{n}</p><Badge value={String(s??'UNKNOWN')} kind={s==='ONLINE'||s==='READY'?'good':'warn'}/>{n==='AI prompt'&&<p className="mt-2 text-[10px] text-slate-600">{system?.aiPrompt?.model??'No model configured'}</p>}</div>)}</div> }

function OpportunityDetail({item,onClose,onStart,busy}:{item:Opportunity;onClose:()=>void;onStart:(id:string)=>void;busy:boolean}) { const a=item.analysis; const matches=parse(a?.skillFitReasonsJson),gaps=parse(a?.skillGapsJson),risks=parse(a?.riskEvidenceJson); return <div className="fixed inset-0 z-50 flex justify-end bg-black/70 backdrop-blur-sm" onMouseDown={onClose}><aside onMouseDown={e=>e.stopPropagation()} className="h-full w-full max-w-3xl overflow-auto border-l border-white/[.08] bg-[#0b0f16] shadow-2xl"><div className="sticky top-0 z-10 flex items-center border-b border-white/[.06] bg-[#0b0f16]/90 p-5 backdrop-blur"><div><p className="label">{item.provider} · {item.organization??'UNKNOWN SPONSOR'}</p><h2 className="mt-1 font-bold">{item.title}</h2></div><button className="ml-auto rounded-lg p-2 hover:bg-white/5" onClick={onClose}><X size={19}/></button></div><div className="space-y-6 p-5 sm:p-7"><div className="grid grid-cols-2 gap-3 sm:grid-cols-4"><MetricMini label="Reward" value={item.rewardAmount?`${item.rewardAmount} ${nice(item.rewardCurrency)}`:'Unverified'}/><MetricMini label="Fit" value={`${a?.skillFitScore??0}%`}/><MetricMini label="AI assist" value={`${a?.aiAssistPercent??0}%`}/><MetricMini label="Score" value={`${a?.opportunityScore??0}/100`} accent/></div><div className="grid gap-4 sm:grid-cols-2"><Info title="KYC verification"><Badge value={item.kycStatus} kind={kycKind(item.kycStatus)}/><p>{item.kycEvidence}</p></Info><Info title="Risk assessment"><Badge value={a?.riskLevel??'UNKNOWN'} kind={riskKind(a?.riskLevel)}/>{risks.map(x=><p key={x}>• {x}</p>)}</Info><Info title="Why it matches me">{matches.length?matches.map(x=><p key={x} className="text-emerald-300">✓ {x}</p>):<p>No strong matched keywords found.</p>}</Info><Info title="Why it might not">{gaps.length?gaps.map(x=><p key={x} className="text-amber-300">△ {x}</p>):<p>No significant deterministic skill gaps detected.</p>}</Info></div><Info title="Effort & estimated value"><div className="grid grid-cols-2 gap-3 sm:grid-cols-4"><MetricMini label="Estimate" value={`${a?.minimumHours??0}–${a?.maximumHours??0}h`}/><MetricMini label="Likely" value={`${a?.likelyHours??0}h`}/><MetricMini label="Est. EV" value={money(a?.estimatedExpectedValueUsd)}/><MetricMini label="Est. EV/hour" value={money(a?.estimatedExpectedValuePerHourUsd)}/></div><p className="text-amber-200/70">Heuristic estimates, not objective probabilities or guarantees.</p></Info><Info title="Required work"><p className="whitespace-pre-wrap">{item.description}</p></Info><Info title="Source evidence">{item.evidence.map(e=><div key={e.id} className="border-l border-slate-700 pl-3"><Badge value={e.evidenceType}/><p>{e.extractedText}</p></div>)}{item.sourceUrl&&<a className="inline-flex items-center gap-1 text-cyan-300" href={item.sourceUrl} target="_blank" rel="noreferrer">Open original source <ExternalLink size={12}/></a>}</Info><div><button disabled={busy||a?.riskLevel==='CRITICAL'} onClick={()=>onStart(item.id)} className="primary w-full justify-center py-3 disabled:cursor-not-allowed disabled:opacity-40"><BriefcaseBusiness size={16}/>{a?.riskLevel==='CRITICAL'?'Blocked: critical risk':busy?'Generating work prompt…':'Start work & generate prompt'}</button>{busy&&<p className="mt-2 text-center text-[10px] text-slate-500">Codex is preparing the prompt. This can take 1–3 minutes; keep this page open.</p>}</div></div></aside></div> }
function Info({title,children}:{title:string;children:React.ReactNode}) { return <section className="space-y-3 rounded-xl border border-white/[.06] bg-white/[.02] p-5"><h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">{title}</h3><div className="space-y-2 text-xs leading-relaxed text-slate-500">{children}</div></section> }
function MetricMini({label,value,accent=false}:{label:string;value:string;accent?:boolean}) { return <div className="rounded-lg border border-white/[.05] bg-black/20 p-3"><p className="label">{label}</p><strong className={`text-sm ${accent?'text-cyan-300':'text-slate-200'}`}>{value}</strong></div> }
function ImportModal({onClose,onImported,onError}:{onClose:()=>void;onImported:()=>void;onError:(s:string)=>void}) { const [url,setUrl]=useState(''); const [title,setTitle]=useState(''); const [description,setDescription]=useState(''); const [busy,setBusy]=useState(false); const submit=async()=>{setBusy(true);try{await api('/api/opportunities/import',{method:'POST',headers:jsonHeaders,body:JSON.stringify({url:url||null,title:title||null,description})});await onImported()}catch(e){onError((e as Error).message)}finally{setBusy(false)}}; return <div className="fixed inset-0 z-50 grid place-items-center bg-black/75 p-4 backdrop-blur-sm"><div className="w-full max-w-xl rounded-2xl border border-white/[.08] bg-[#0d121a] p-6 shadow-2xl"><div className="mb-5 flex items-start justify-between"><div><h2 className="font-bold">Import opportunity</h2><p className="mt-1 text-xs text-slate-500">GitHub issue URLs can be fetched; paste text for other sources.</p></div><button onClick={onClose}><X size={18}/></button></div><div className="space-y-3"><input className="input" value={url} onChange={e=>setUrl(e.target.value)} placeholder="https://github.com/org/repo/issues/123"/><input className="input" value={title} onChange={e=>setTitle(e.target.value)} placeholder="Title (optional)"/><textarea className="input min-h-44 resize-y" value={description} onChange={e=>setDescription(e.target.value)} placeholder="Paste bounty description…"/><p className="text-[10px] text-slate-600">External content is treated as untrusted. Seed/private-key requests and prompt injection are flagged as critical risk.</p><button disabled={busy||(!url&&!description)} onClick={()=>void submit()} className="primary w-full justify-center py-3 disabled:opacity-40"><Bot size={16}/>{busy?'Analyzing…':'Import & analyze'}</button></div></div></div> }
function Empty({text}:{text:string}) { return <div className="p-10 text-center"><Filter className="mx-auto mb-3 text-slate-800"/><p className="text-xs text-slate-600">{text}</p></div> }

export default App
