namespace MigrateToCopilot.Core;

/// <summary>Self-contained interactive report page. No external scripts, fonts or CDNs, so it works offline.</summary>
internal static class HtmlTemplate
{
    public const string Page = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Claude Enterprise to Microsoft 365 Copilot: opportunity report</title>
<style>
  :root{--bg:#f5f7fa;--card:#fff;--ink:#1b2430;--muted:#5b6675;--line:#e3e8ef;--accent:#1f6fd1;
        --move:#1a8f5a;--review:#c78a00;--keep:#7a4fd6;--warn:#b54708;--radius:10px}
  *{box-sizing:border-box}
  body{margin:0;font:14px/1.45 "Segoe UI",system-ui,-apple-system,sans-serif;background:var(--bg);color:var(--ink)}
  header{background:#14213d;color:#fff;padding:22px 32px}
  header h1{margin:0 0 4px;font-size:22px;font-weight:600}
  header .meta{color:#b9c4d6;font-size:13px}
  main{max-width:1320px;margin:0 auto;padding:22px 32px 60px}
  .notes{background:#fff7ed;border:1px solid #fed7aa;color:#7c2d12;border-radius:var(--radius);padding:10px 14px;margin-bottom:18px}
  .notes li{margin:3px 0}
  .kpis{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;margin-bottom:18px}
  .kpi{background:var(--card);border:1px solid var(--line);border-radius:var(--radius);padding:14px 16px}
  .kpi .v{font-size:26px;font-weight:650;margin-top:2px}
  .kpi .l{color:var(--muted);font-size:12.5px}
  .kpi .s{color:var(--muted);font-size:12px;margin-top:2px}
  .kpi.move .v{color:var(--move)} .kpi.review .v{color:var(--review)} .kpi.keep .v{color:var(--keep)} .kpi.money .v{color:var(--accent)}
  .grid2{display:grid;grid-template-columns:1fr 1fr;gap:14px;margin-bottom:18px}
  @media(max-width:900px){.grid2{grid-template-columns:1fr}}
  .card{background:var(--card);border:1px solid var(--line);border-radius:var(--radius);padding:16px 18px}
  .card h2{font-size:15px;margin:0 0 12px;font-weight:600}
  .bar{display:flex;height:22px;border-radius:6px;overflow:hidden;background:#eef1f5;margin:6px 0 10px}
  .bar div{height:100%}
  .legend{display:flex;flex-wrap:wrap;gap:6px 16px;font-size:12.5px;color:var(--muted)}
  .dot{display:inline-block;width:10px;height:10px;border-radius:3px;margin-right:6px;vertical-align:-1px}
  .hrow{display:grid;grid-template-columns:150px 1fr 56px;align-items:center;gap:10px;margin:7px 0;font-size:13px}
  .hrow .track{background:#eef1f5;border-radius:5px;height:12px;overflow:hidden}
  .hrow .fill{height:100%;background:var(--accent);border-radius:5px}
  .hrow .n{text-align:right;color:var(--muted);font-variant-numeric:tabular-nums}
  .controls{display:flex;flex-wrap:wrap;gap:10px;align-items:center;margin-bottom:10px}
  .controls input,.controls select{font:inherit;padding:7px 10px;border:1px solid var(--line);border-radius:8px;background:#fff;min-width:170px}
  .controls .count{color:var(--muted);margin-left:auto}
  button{font:inherit;padding:7px 12px;border-radius:8px;border:1px solid var(--accent);background:var(--accent);color:#fff;cursor:pointer}
  button.ghost{background:#fff;color:var(--accent)}
  table{width:100%;border-collapse:collapse;font-size:13px}
  th{position:sticky;top:0;background:#f0f3f7;text-align:left;font-weight:600;padding:8px 10px;border-bottom:1px solid var(--line);cursor:pointer;white-space:nowrap;user-select:none}
  th.sorted::after{content:" \25BE";color:var(--muted)} th.sorted.asc::after{content:" \25B4"}
  td{padding:8px 10px;border-bottom:1px solid var(--line);vertical-align:top}
  tr.u:hover{background:#f7f9fc;cursor:pointer}
  .tablewrap{max-height:620px;overflow:auto;border:1px solid var(--line);border-radius:8px}
  #depts thead th{background:#0078D4;color:#fff;border-bottom-color:#0078D4;cursor:default}
  #depts tbody tr:nth-child(even) td{background:#f2f2f2}
  #depts td.nz{font-weight:700}
  .pill{display:inline-block;padding:2px 9px;border-radius:999px;font-size:12px;font-weight:600;white-space:nowrap}
  .pill.Move{background:#e3f5ec;color:var(--move)} .pill.Review{background:#fdf3d7;color:#946700} .pill.Keep{background:#efe8fb;color:var(--keep)}
  .muted{color:var(--muted)}
  .detail td{background:#fafbfd}
  .detail .wrap{display:grid;grid-template-columns:1fr 2fr;gap:18px;padding:6px 4px}
  .detail ul{margin:4px 0 0 18px;padding:0}
  .mgrid{display:grid;grid-template-columns:repeat(auto-fill,minmax(160px,1fr));gap:6px 14px}
  .mgrid div{display:flex;justify-content:space-between;border-bottom:1px dotted var(--line);padding:2px 0}
  .mgrid b{font-variant-numeric:tabular-nums}
  .zero{color:#b4bcc8}
  details.method{margin-top:18px}
  details.method summary{cursor:pointer;font-weight:600;font-size:15px}
  .small{font-size:12.5px}
  footer{color:var(--muted);font-size:12px;margin-top:24px}
  @media print{.controls,button{display:none}.tablewrap{max-height:none;overflow:visible}header{background:#fff;color:#000}}
</style>
</head>
<body>
<header>
  <h1>Claude Enterprise to Microsoft 365 Copilot: opportunity report</h1>
  <div class="meta" id="meta"></div>
</header>
<main>
  <div id="notes"></div>
  <div class="kpis" id="kpis"></div>
  <div class="grid2">
    <div class="card"><h2>Recommendation by user</h2><div id="tierbar"></div><div id="oppbar" style="margin-top:14px"></div></div>
    <div class="card"><h2>Who relies on Claude-only features</h2><div class="muted small" style="margin-bottom:6px">Users meeting each scoring rule. Each one adds weight toward keeping Claude.</div><div id="features"></div></div>
  </div>
  <div class="card" style="margin-bottom:18px"><h2>By department</h2><div class="tablewrap" style="max-height:300px"><table id="depts"></table></div></div>
  <div class="card">
    <h2>Users</h2>
    <div class="controls">
      <input id="q" type="search" placeholder="Search name, email, title…">
      <select id="fTier"><option value="">All recommendations</option><option>Move</option><option>Review</option><option>Keep</option></select>
      <select id="fOpp"><option value="">All opportunities</option></select>
      <select id="fDept"><option value="">All departments</option></select>
      <button class="ghost" id="export">Export filtered CSV</button>
      <span class="count" id="count"></span>
    </div>
    <div class="tablewrap"><table id="users"></table></div>
    <div class="muted small" style="margin-top:8px">Click a row to see why the user got that recommendation and their full usage.</div>
  </div>
  <details class="method card" style="margin-top:18px">
    <summary>How the scoring works</summary>
    <p class="small">Each user starts at 0. Every rule they meet over the period adds points toward <b>Keep on Claude</b>, because it shows reliance on capability that may not carry over to Copilot.
    Users who mostly chat, mostly work inside Office apps, or are inactive score low and are good candidates to move.
    The rules and thresholds are in <code>MigrateToCopilot.settings.json</code> and can be changed for each customer.</p>
    <div id="tiers" class="small"></div>
    <table id="rules" style="margin-top:10px"></table>
    <p class="small muted">The analysis uses activity counts only, never conversation content. It shows how people use Claude, not how valuable that work is, so confirm Review and borderline Move users with the people themselves before changing licenses.</p>
  </details>
  <footer id="foot"></footer>
</main>
<script>
const D = /*__DATA__*/null;
const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c]));
const fmt = n => (n ?? 0).toLocaleString();
const money = n => n == null ? "" : new Intl.NumberFormat(undefined,{style:"currency",currency:D.savings.currency||"USD",maximumFractionDigits:0}).format(n);
const users = D.users;
const tierColor = {Move:"var(--move)",Review:"var(--review)",Keep:"var(--keep)"};
const oppColors = ["#1a8f5a","#3fb27f","#c78a00","#7a4fd6","#a98be8","#d9534f","#8a94a3","#5b6675"];

document.getElementById("meta").textContent =
  `Usage ${D.periodStart} to ${D.periodEnd} · Claude data: ${D.claudeSource} · Licenses: ${D.licenseSource} · Generated ${new Date(D.generatedUtc).toLocaleString()}` +
  (D.pseudonymized ? " · Names pseudonymized" : "");

if (D.notes.length) document.getElementById("notes").innerHTML =
  `<div class="notes"><b>Notes</b><ul>${D.notes.map(n=>`<li>${esc(n)}</li>`).join("")}</ul></div>`;

const count = (f) => users.filter(f).length;
const nMove = count(u=>u.tier==="Move"), nReview = count(u=>u.tier==="Review"), nKeep = count(u=>u.tier==="Keep");
const pct = n => users.length ? Math.round(100*n/users.length) + "%" : "0%";
const k = [];
k.push(`<div class="kpi"><div class="l">Claude users analyzed</div><div class="v">${fmt(users.length)}</div></div>`);
k.push(`<div class="kpi move"><div class="l">Move to Copilot</div><div class="v">${fmt(nMove)}</div><div class="s">${pct(nMove)} of users</div></div>`);
k.push(`<div class="kpi review"><div class="l">Review with user</div><div class="v">${fmt(nReview)}</div><div class="s">${pct(nReview)} of users</div></div>`);
k.push(`<div class="kpi keep"><div class="l">Keep on Claude</div><div class="v">${fmt(nKeep)}</div><div class="s">${pct(nKeep)} of users</div></div>`);
if (D.hasLicenseData) {
  k.push(`<div class="kpi"><div class="l">Copilot licenses needed</div><div class="v">${fmt(D.savings.copilotLicensesNeeded)}</div><div class="s">${fmt(D.savings.copilotCoveredBySpareSeats)} covered by unassigned seats</div></div>`);
  if (D.copilotSeatsAvailable != null) k.push(`<div class="kpi"><div class="l">Unassigned Copilot seats</div><div class="v">${fmt(D.copilotSeatsAvailable)}</div><div class="s">of ${fmt(D.copilotSeatsPurchased)} purchased</div></div>`);
}
if (D.savings.annualNet != null) k.push(`<div class="kpi money"><div class="l">Estimated net annual change</div><div class="v">${money(D.savings.annualNet)}</div><div class="s">${fmt(D.savings.claudeSeatsFreed)} Claude seats freed, ${fmt(D.savings.copilotLicensesToBuy)} Copilot to buy</div></div>`);
document.getElementById("kpis").innerHTML = k.join("");

function stacked(el, parts, title){
  const total = parts.reduce((a,p)=>a+p.n,0) || 1;
  el.innerHTML = `<div class="small muted">${esc(title)}</div><div class="bar">${parts.map(p=>`<div title="${esc(p.label)}: ${p.n}" style="width:${100*p.n/total}%;background:${p.c}"></div>`).join("")}</div>` +
    `<div class="legend">${parts.map(p=>`<span><span class="dot" style="background:${p.c}"></span>${esc(p.label)} <b>${fmt(p.n)}</b></span>`).join("")}</div>`;
}
stacked(document.getElementById("tierbar"), [
  {label:"Move",n:nMove,c:tierColor.Move},{label:"Review",n:nReview,c:tierColor.Review},{label:"Keep",n:nKeep,c:tierColor.Keep}], "Tier");
const opps = Object.entries(users.reduce((a,u)=>(a[u.opportunity]=(a[u.opportunity]||0)+1,a),{})).sort((a,b)=>b[1]-a[1]);
stacked(document.getElementById("oppbar"), opps.map(([label,n],i)=>({label,n,c:oppColors[i%oppColors.length]})), "Licensing opportunity");

const fmax = Math.max(1, ...Object.values(D.featureAdoption));
document.getElementById("features").innerHTML = D.rules.map(r => {
  const n = D.featureAdoption[r.name] || 0;
  return `<div class="hrow"><span>${esc(r.name)}</span><div class="track"><div class="fill" style="width:${100*n/fmax}%"></div></div><span class="n">${fmt(n)}</span></div>`;
}).join("");

// Departments
const depts = {};
users.forEach(u => { const d = u.department || "(none)"; (depts[d] ||= {n:0,Move:0,Review:0,Keep:0,cand:0}); depts[d].n++; depts[d][u.tier]++; if (u.opportunity==="Copilot license candidate") depts[d].cand++; });
document.getElementById("depts").innerHTML = `<thead><tr><th>Department</th><th>Users</th><th>Move</th><th>Review</th><th>Keep</th>${D.hasLicenseData?"<th>Copilot license candidates</th>":""}</tr></thead><tbody>` +
  Object.entries(depts).sort((a,b)=>b[1].n-a[1].n).map(([d,v]) =>
   `<tr><td>${esc(d)}</td><td>${v.n}</td>${[v.Move,v.Review,v.Keep].map(n=>`<td${n?' class="nz"':""}>${n}</td>`).join("")}${D.hasLicenseData?`<td${v.cand?' class="nz"':""}>${v.cand}</td>`:""}</tr>`).join("") + "</tbody>";

// Filters
const fOpp = document.getElementById("fOpp"), fDept = document.getElementById("fDept"), fTier = document.getElementById("fTier"), q = document.getElementById("q");
opps.forEach(([o]) => fOpp.insertAdjacentHTML("beforeend", `<option>${esc(o)}</option>`));
Object.keys(depts).sort().forEach(d => fDept.insertAdjacentHTML("beforeend", `<option>${esc(d)}</option>`));

const cols = [
  {k:"displayName", t:"Name", f:u=>`<b>${esc(u.displayName)}</b><div class="muted small">${esc(u.email)}</div>`},
  {k:"department", t:"Department", f:u=>esc(u.department)+(u.jobTitle?`<div class="muted small">${esc(u.jobTitle)}</div>`:"")},
  {k:"tier", t:"Recommendation", f:u=>`<span class="pill ${u.tier}">${u.tier}</span>`},
  {k:"score", t:"Score", f:u=>u.score},
  {k:"opportunity", t:"Opportunity", f:u=>esc(u.opportunity)},
  {k:"hasCopilotLicense", t:"Copilot license", f:u=>u.hasCopilotLicense==null?'<span class="muted">Unknown</span>':(u.hasCopilotLicense?"Yes":"No")},
  {k:"primaryUse", t:"Mainly uses", f:u=>esc(u.primaryUse)},
  {k:"activityLevel", t:"Activity", f:u=>esc(u.activityLevel)},
  {k:"total", t:"Messages", f:u=>fmt(u.keyMetrics["Total messages"]), v:u=>u.keyMetrics["Total messages"]||0},
];
if (!D.hasLicenseData) cols.splice(5,1);
let sortKey = "score", asc = true, open = null;

function filtered(){
  const s = q.value.trim().toLowerCase();
  return users.filter(u =>
    (!fTier.value || u.tier===fTier.value) && (!fOpp.value || u.opportunity===fOpp.value) &&
    (!fDept.value || (u.department||"(none)")===fDept.value) &&
    (!s || [u.displayName,u.email,u.jobTitle,u.department].some(x => (x||"").toLowerCase().includes(s))));
}
function render(){
  const col = cols.find(c=>c.k===sortKey);
  const val = u => col && col.v ? col.v(u) : (u[sortKey] ?? "");
  const tierOrder = {Move:0,Review:1,Keep:2};
  const rows = filtered().sort((a,b)=>{
    let x = val(a), y = val(b);
    if (sortKey==="tier") { x = tierOrder[x]; y = tierOrder[y]; }
    if (sortKey==="hasCopilotLicense") { x = x==null?2:+x; y = y==null?2:+y; }
    const r = typeof x === "number" && typeof y === "number" ? x-y : String(x).localeCompare(String(y));
    return asc ? r : -r;
  });
  document.getElementById("count").textContent = `${rows.length} of ${users.length} users`;
  const head = `<thead><tr>${cols.map(c=>`<th data-k="${c.k}" class="${c.k===sortKey?"sorted"+(asc?" asc":""):""}">${c.t}</th>`).join("")}</tr></thead>`;
  const body = rows.map(u => {
    const main = `<tr class="u" data-e="${esc(u.email)}">${cols.map(c=>`<td>${c.f(u)}</td>`).join("")}</tr>`;
    if (open !== u.email) return main;
    const metrics = D.metricLabels.map(l => { const v = u.keyMetrics[l]||0; return `<div class="${v?"":"zero"}"><span>${esc(l)}</span><b>${fmt(v)}</b></div>`; }).join("");
    const lic = D.hasLicenseData ? `<p class="small"><b>Copilot last used:</b> ${esc(u.copilotLastActivity || (u.hasCopilotLicense ? "No activity in the report period" : "No license"))}</p>` : "";
    return main + `<tr class="detail"><td colspan="${cols.length}"><div class="wrap"><div><b>Why ${esc(u.tier)}</b><ul>${u.reasons.map(r=>`<li>${esc(r)}</li>`).join("")}</ul>
      <p class="small"><b>Last Claude activity:</b> ${esc(u.claudeLastActivity || "None")}</p>${lic}</div><div><b>Usage in the period</b><div class="mgrid" style="margin-top:6px">${metrics}</div></div></div></td></tr>`;
  }).join("");
  const t = document.getElementById("users");
  t.innerHTML = head + `<tbody>${body}</tbody>`;
  t.querySelectorAll("th").forEach(th => th.onclick = () => { const k2 = th.dataset.k; asc = sortKey===k2 ? !asc : true; sortKey = k2; render(); });
  t.querySelectorAll("tr.u").forEach(tr => tr.onclick = () => { open = open===tr.dataset.e ? null : tr.dataset.e; render(); });
}
[q,fTier,fOpp,fDept].forEach(e => e.addEventListener("input", render));
render();

document.getElementById("export").onclick = () => {
  const cell = s => { s = String(s ?? ""); if (/^[=+\-@]/.test(s)) s = "'" + s; return /[",\n]/.test(s) ? `"${s.replace(/"/g,'""')}"` : s; };
  const hdr = ["Email","Name","Department","Job title","Recommendation","Score","Opportunity","Has Copilot license","Primary use","Activity","Reasons",...D.metricLabels];
  const lines = [hdr.map(cell).join(",")].concat(filtered().map(u => [u.email,u.displayName,u.department,u.jobTitle,u.tier,u.score,u.opportunity,
    u.hasCopilotLicense==null?"Unknown":(u.hasCopilotLicense?"Yes":"No"),u.primaryUse,u.activityLevel,u.reasons.join("; "),...D.metricLabels.map(l=>u.keyMetrics[l]||0)].map(cell).join(",")));
  const a = document.createElement("a");
  a.href = URL.createObjectURL(new Blob(["﻿"+lines.join("\n")], {type:"text/csv"}));
  a.download = "copilot-opportunities-filtered.csv"; a.click();
};

const T = D.tiers;
document.getElementById("tiers").innerHTML = `<p><span class="pill Move">Move</span> score 0 to ${T.moveMaxScore}, or inactive (fewer than ${T.inactiveMaxMessages} messages and no Code or Cowork sessions) &nbsp; ` +
  `<span class="pill Review">Review</span> score ${T.moveMaxScore+1} to ${T.reviewMaxScore} &nbsp; <span class="pill Keep">Keep</span> score ${T.reviewMaxScore+1}+</p>`;
document.getElementById("rules").innerHTML = `<thead><tr><th>Rule</th><th>Metric</th><th>At least</th><th>Points</th><th>Users</th></tr></thead><tbody>` +
  D.rules.map(r=>`<tr><td>${esc(r.name)}</td><td><code>${esc(r.metric)}</code></td><td>${fmt(r.threshold)}</td><td>${r.points}</td><td>${fmt(D.featureAdoption[r.name]||0)}</td></tr>`).join("") + "</tbody>";
document.getElementById("foot").textContent = "Generated by MigrateTo-Copilot. Activity counts come from the Claude Enterprise Analytics API; license data from " + D.licenseSource + ".";
</script>
</body>
</html>
""";
}
