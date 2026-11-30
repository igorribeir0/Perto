import { useEffect, useState, type FormEvent } from 'react';
import { ArrowLeft, ArrowRight, CalendarDays, Check, CheckCircle2, CirclePlus, Copy, HeartHandshake, ListTodo, LogOut, MapPin, Plus, Receipt, ShoppingBag, Sparkles, Trash2, Users, Wallet } from 'lucide-react';

type User = { id: string; name: string; email: string };
type PlanSummary = { id: string; title: string; description?: string; eventDate?: string; inviteCode: string; memberCount: number; itemCount: number };
type Member = { userId: string; name: string };
type Item = { id: string; name: string; done: boolean };
type Expense = { id: string; description: string; amount: number; paidByUserId: string };
type Balance = { userId: string; name: string; paid: number; owes: number; balance: number };
type Plan = PlanSummary & { ownerId: string; members: Member[]; items: Item[]; expenses: Expense[]; totalExpenses: number; balances: Balance[] };
const money = (n:number) => new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(n);
const API = import.meta.env.VITE_API_URL || '';
async function request<T>(path:string, method='GET', body?:unknown, token?:string):Promise<T> {
  const response = await fetch(`${API}${path}`, { method, headers: { ...(body !== undefined ? { 'Content-Type':'application/json' } : {}), ...(token ? { Authorization:`Bearer ${token}` } : {}) }, body:body === undefined?undefined:JSON.stringify(body) });
  if (!response.ok) {
    const data = await response.json().catch(() => null);
    throw new Error(data?.error || (response.status===401 ? 'Acesso expirado ou credenciais incorretas.' : `Não foi possível concluir a operação (${response.status}).`));
  }
  if (response.status===204) return undefined as T;
  return response.json();
}
function IconMark(){return <div className="mark"><MapPin size={22} strokeWidth={2.8}/></div>}

export default function App() {
  const [token,setToken] = useState(localStorage.getItem('perto_token')||'');
  const [user,setUser] = useState<User|null>(()=>{try{return JSON.parse(localStorage.getItem('perto_user')||'null')}catch{return null}});
  const [plans,setPlans] = useState<PlanSummary[]>([]);
  const [selected,setSelected] = useState<Plan|null>(null);
  const [view,setView] = useState<'home'|'create'|'join'|'plan'>('home');
  const [error,setError] = useState('');
  const [success,setSuccess] = useState('');
  const [busy,setBusy] = useState(false);
  const [authMode,setAuthMode] = useState<'login'|'register'>('register');
  const [name,setName] = useState('');
  const [email,setEmail] = useState('');
  const [password,setPassword] = useState('');
  const [title,setTitle] = useState('');
  const [description,setDescription] = useState('');
  const [eventDate,setEventDate] = useState('');
  const [invite,setInvite] = useState('');
  const [itemName,setItemName] = useState('');
  const [expenseName,setExpenseName] = useState('');
  const [expenseAmount,setExpenseAmount] = useState('');
  const [payer,setPayer] = useState('');
  const [tab,setTab] = useState<'items'|'expenses'>('items');

  function fail(e:unknown){setError(e instanceof Error?e.message:'Erro inesperado.');}
  async function refreshPlans(t=token){ if(!t)return; try{setPlans(await request<PlanSummary[]>('/api/plans','GET',undefined,t));}catch(e){fail(e);} }
  async function refreshPlan(id:string,t=token){try{const p=await request<Plan>(`/api/plans/${id}`,'GET',undefined,t);setSelected(p);return p;}catch(e){fail(e);return null;}}
  useEffect(()=>{ if(token) void refreshPlans(token); },[token]);
  useEffect(()=>{ if(token&&user){const url=new URL(window.location.href);const code=url.searchParams.get('join');if(code){setInvite(code);setView('join');}}},[token,user]);
  async function action(f:()=>Promise<void>){setBusy(true);setError('');setSuccess('');try{await f()}catch(e){fail(e)}finally{setBusy(false)}}
  function logout(){localStorage.removeItem('perto_token');localStorage.removeItem('perto_user');setToken('');setUser(null);setSelected(null);setView('home')}
  function open(p:PlanSummary){setView('plan');void refreshPlan(p.id);setTab('items')}
  async function authenticate(e:FormEvent){e.preventDefault();await action(async()=>{
    const res=await request<{token:string;user:User}>(`/api/auth/${authMode}`,'POST',authMode==='register'?{name,email,password}:{email,password});
    localStorage.setItem('perto_token',res.token);localStorage.setItem('perto_user',JSON.stringify(res.user));setToken(res.token);setUser(res.user);setPassword('');
  })}
  async function create(e:FormEvent){e.preventDefault();await action(async()=>{
    const p=await request<PlanSummary>('/api/plans','POST',{title,description,eventDate:eventDate?new Date(eventDate).toISOString():null},token);
    setTitle('');setDescription('');setEventDate('');await refreshPlans();await refreshPlan(p.id);setView('plan');
  })}
  async function join(e:FormEvent){e.preventDefault();await action(async()=>{
    const code=invite.trim().split('/').pop()?.split('?')[0]||'';
    const p=await request<PlanSummary>(`/api/plans/join/${encodeURIComponent(code)}`,'POST',{},token);
    await refreshPlans();await refreshPlan(p.id);setView('plan');window.history.replaceState({},'',window.location.pathname);
  })}
  async function addItem(e:FormEvent){e.preventDefault();if(!selected)return;await action(async()=>{
    await request(`/api/plans/${selected.id}/items`,'POST',{name:itemName},token);setItemName('');await refreshPlan(selected.id);
  })}
  async function toggleItem(item:Item){if(!selected)return;await action(async()=>{
    await request(`/api/plans/${selected.id}/items/${item.id}`,'PATCH',{done:!item.done},token);await refreshPlan(selected.id);
  })}
  async function deleteItem(item:Item){if(!selected)return;await action(async()=>{
    await request(`/api/plans/${selected.id}/items/${item.id}`,'DELETE',undefined,token);await refreshPlan(selected.id);
  })}
  async function addExpense(e:FormEvent){e.preventDefault();if(!selected)return;await action(async()=>{
    const value=Number(expenseAmount.replace(',','.'));
    if(!Number.isFinite(value)||value<=0)throw new Error('Informe um valor válido.');
    await request(`/api/plans/${selected.id}/expenses`,'POST',{description:expenseName,amount:value,paidByUserId:payer||user?.id},token);
    setExpenseName('');setExpenseAmount('');await refreshPlan(selected.id);
  })}
  async function deleteExpense(expense:Expense){if(!selected)return;await action(async()=>{
    await request(`/api/plans/${selected.id}/expenses/${expense.id}`,'DELETE',undefined,token);await refreshPlan(selected.id);
  })}
  async function copyLink(){if(!selected)return;const url=`${location.origin}/?join=${selected.inviteCode}`;try{await navigator.clipboard.writeText(url);setSuccess('Link copiado!')}catch{setError('Não foi possível copiar. Copie o endereço manualmente: '+url)}}
  const topbar=<header className="topbar"><div className="container topinner"><div className="brand" onClick={()=>{setView('home');setSelected(null)}}><IconMark/><span>Perto<span className="dot">.</span></span></div><div className="toplinks"><span className="headline-note">Seu dia, mais simples.</span>{user&&<><span className="avatar">{user.name[0]?.toUpperCase()}</span><button className="iconbutton" title="Sair" onClick={logout}><LogOut size={19}/></button></>}</div></div></header>;
  return <><div className="page-glow"></div>{topbar}<main className="container main">
    {error&&<div role="alert" className="notice error">{error}<button onClick={()=>setError('')}>×</button></div>}
    {success&&<div role="status" className="notice success">{success}<button onClick={()=>setSuccess('')}>×</button></div>}
    {!user?<div className="auth-layout"><section className="hero-side"><div className="eyebrow"><Sparkles size={15}/> SUA VIDA MAIS LEVE</div><h1>Mais momentos.<br/><em>Menos complicação.</em></h1><p>Organize o churrasco, divida a conta, monte uma lista e combine tudo com quem importa. Em um só lugar.</p><div className="value-list"><div><div className="value-icon"><Users size={21}/></div>Planos compartilhados com amigos</div><div><div className="value-icon"><Wallet size={21}/></div>Divisão transparente de despesas</div><div><div className="value-icon"><ListTodo size={21}/></div>Listas colaborativas que funcionam</div></div><div className="hero-decoration">P<span>✦</span></div></section><section className="auth-card"><div className="auth-head"><span className="overline">BEM-VINDO AO PERTO</span><h2>{authMode==='register'?'Vamos começar?':'Bom ter você de volta'}</h2><p>{authMode==='register'?'Crie sua conta grátis e organize seu primeiro plano.':'Entre para ver seus planos e despesas.'}</p></div><form onSubmit={authenticate} className="form">{authMode==='register'&&<label>Seu nome<input autoComplete="name" required minLength={2} value={name} onChange={e=>setName(e.target.value)} placeholder="Como podemos te chamar?"/></label>}<label>E-mail<input type="email" autoComplete="email" required value={email} onChange={e=>setEmail(e.target.value)} placeholder="voce@email.com"/></label><label>Senha<input type="password" autoComplete={authMode==='register'?'new-password':'current-password'} required minLength={authMode==='register'?10:1} value={password} onChange={e=>setPassword(e.target.value)} placeholder={authMode==='register'?'Mínimo 10 caracteres':'Sua senha'}/></label><button className="primary" disabled={busy}>{authMode==='register'?'Criar minha conta':'Entrar no Perto'} <ArrowRight size={18}/></button></form><div className="auth-switch">{authMode==='register'?'Já tem uma conta?':'Ainda não tem conta?'} <button onClick={()=>{setAuthMode(authMode==='register'?'login':'register');setError('')}}>{authMode==='register'?'Entrar':'Cadastre-se grátis'}</button></div><div className="auth-foot">Sem cartão de crédito. Só o que realmente importa.</div></section></div>
    :view==='home'?<><div className="greeting"><div><div className="eyebrow"><Sparkles size={15}/> SUA CENTRAL</div><h1>Oi, {user.name.split(' ')[0]} <span className="wave">✳</span></h1><p>Vamos deixar o dia mais simples?</p></div><button className="primary" onClick={()=>setView('create')}><Plus size={18}/> Criar novo plano</button></div><div className="quick-grid"><button className="quick-card" onClick={()=>setView('create')}><span className="quick-icon peach"><HeartHandshake size={24}/></span><span><b>Organizar um rolê</b><small>Convide amigos e combine tudo</small></span><ArrowRight className="quick-arrow" size={20}/></button><button className="quick-card" onClick={()=>setView('join')}><span className="quick-icon mint"><Users size={24}/></span><span><b>Entrar em um plano</b><small>Recebeu um convite? Entre aqui</small></span><ArrowRight className="quick-arrow" size={20}/></button></div><div className="section-title"><div><span className="overline">TUDO NO MESMO LUGAR</span><h2>Seus planos <span className="count">{plans.length}</span></h2></div></div>{plans.length===0?<div className="empty"><div className="empty-art">✦ <span>☀</span> ✦</div><h3>Seu próximo momento começa aqui.</h3><p>Crie um plano para juntar as pessoas, organizar tarefas e dividir as contas sem confusão.</p><button className="secondary" onClick={()=>setView('create')}><CirclePlus size={18}/> Criar primeiro plano</button></div>:<div className="plans-grid">{plans.map(p=><button key={p.id} className="plan-card" onClick={()=>open(p)}><div className="plan-icon"><CalendarDays size={25}/></div><b>{p.title}</b><p>{p.description||'Bora organizar juntos!'}</p><div className="card-meta"><span><Users size={16}/>{p.memberCount} pessoas</span><span><ListTodo size={16}/>{p.itemCount} itens</span></div><span className="open-plan">Ver plano <ArrowRight size={16}/></span></button>)}</div>}</>
    :view==='create'?<div className="editor"><button className="back" onClick={()=>setView('home')}><ArrowLeft size={18}/> Voltar</button><div className="editor-head"><div className="overline">UM NOVO MOMENTO</div><h1>O que vamos combinar?</h1><p>Dê um nome ao plano. Depois você poderá convidar todo mundo.</p></div><form className="form" onSubmit={create}><label>Nome do plano<input required maxLength={120} value={title} onChange={e=>setTitle(e.target.value)} placeholder="Ex.: Churrasco de sábado"/></label><label>Descrição (opcional)<textarea rows={3} value={description} onChange={e=>setDescription(e.target.value)} placeholder="O que você está planejando?"/></label><label>Data (opcional)<input type="datetime-local" value={eventDate} onChange={e=>setEventDate(e.target.value)}/></label><button className="primary" disabled={busy}>Criar plano <ArrowRight size={18}/></button></form></div>
    :view==='join'?<div className="editor"><button className="back" onClick={()=>setView('home')}><ArrowLeft size={18}/> Voltar</button><div className="editor-head"><div className="overline">MAIS GENTE, MAIS HISTÓRIAS</div><h1>Entrar em um plano</h1><p>Cole o código ou link que alguém compartilhou com você.</p></div><form className="form" onSubmit={join}><label>Código de convite<input required value={invite} onChange={e=>setInvite(e.target.value)} placeholder="Ex.: a1b2c3d4e5"/></label><button className="primary" disabled={busy}>Participar <ArrowRight size={18}/></button></form></div>
    :selected?<><button className="back" onClick={()=>{setSelected(null);setView('home');void refreshPlans()}}><ArrowLeft size={18}/> Todos os planos</button><section className="plan-banner"><div><div className="eyebrow"><Sparkles size={15}/> PLANO COMPARTILHADO</div><h1>{selected.title}</h1><p>{selected.description||'Organize, compartilhe e aproveite.'}</p><div className="banner-tags"><span><Users size={15}/>{selected.members.length} participantes</span>{selected.eventDate&&<span><CalendarDays size={15}/>{new Date(selected.eventDate).toLocaleDateString('pt-BR')}</span>}</div></div><div className="banner-icon"><HeartHandshake size={58}/></div></section><div className="plan-layout"><div className="plan-work"><div className="switch-tabs"><button className={tab==='items'?'active':''} onClick={()=>setTab('items')}><ListTodo size={18}/> Lista ({selected.items.length})</button><button className={tab==='expenses'?'active':''} onClick={()=>setTab('expenses')}><Receipt size={18}/> Despesas ({selected.expenses.length})</button></div>{tab==='items'?<section className="panel"><div className="panel-title"><h2>O que falta fazer?</h2><p>Todo mundo pode adicionar e marcar itens.</p></div><form className="inline-form" onSubmit={addItem}><input required maxLength={150} value={itemName} onChange={e=>setItemName(e.target.value)} placeholder="Adicionar item à lista..."/><button className="primary square" title="Adicionar" disabled={busy}><Plus size={20}/></button></form><div className="item-list">{selected.items.length===0?<p className="muted">Sua lista está vazia. Que tal adicionar o primeiro item?</p>:selected.items.map(item=><div className="item-row" key={item.id}><button className={'checkbtn '+(item.done?'checked':'')} aria-label={item.done?'Desmarcar':'Concluir'} onClick={()=>void toggleItem(item)}>{item.done&&<Check size={15}/>}</button><span className={item.done?'struck':''}>{item.name}</span><button className="ghost delete" title="Excluir item" onClick={()=>void deleteItem(item)}><Trash2 size={17}/></button></div>)}</div></section>:<section className="panel"><div className="panel-title"><h2>Despesas do grupo</h2><p>Registre quem pagou, e a conta é dividida igualmente entre os participantes.</p></div><form className="expense-form" onSubmit={addExpense}><label>O que foi pago?<input required maxLength={150} value={expenseName} onChange={e=>setExpenseName(e.target.value)} placeholder="Ex.: Pizza"/></label><label>Valor (R$)<input required inputMode="decimal" value={expenseAmount} onChange={e=>setExpenseAmount(e.target.value)} placeholder="45,90"/></label><label>Quem pagou?<select value={payer||user?.id} onChange={e=>setPayer(e.target.value)}>{selected.members.map(m=><option key={m.userId} value={m.userId}>{m.name}</option>)}</select></label><button disabled={busy} className="primary"><Plus size={18}/> Adicionar despesa</button></form><div className="item-list">{selected.expenses.length===0?<p className="muted">Nenhuma despesa registrada ainda.</p>:selected.expenses.map(e=><div className="expense-row" key={e.id}><div className="expense-icon"><Wallet size={19}/></div><div><b>{e.description}</b><small>Pago por {selected.members.find(m=>m.userId===e.paidByUserId)?.name||'Participante'}</small></div><strong>{money(e.amount)}</strong>{selected.ownerId===user.id&&<button className="ghost delete" title="Excluir despesa" onClick={()=>void deleteExpense(e)}><Trash2 size={16}/></button>}</div>)}</div></section>}</div><aside className="plan-aside"><section className="summary-card"><span className="overline">RESUMO DO GRUPO</span><div className="summary-total">{money(selected.totalExpenses)}</div><p>Total registrado</p><div className="divider"></div><b>Quanto cabe a cada um?</b><div className="balance-list">{selected.balances.map(b=><div key={b.userId} className="balance"><div><span className="mini-avatar">{b.name[0]?.toUpperCase()}</span>{b.name}</div><strong>{money(b.owes)}</strong></div>)}</div><p className="tiny">O saldo individual considera quanto cada participante já pagou. Valores positivos indicam crédito no grupo.</p>{selected.balances.some(b=>b.paid>0)&&<><div className="divider"></div><b>Saldos</b><div className="balance-list">{selected.balances.map(b=><div key={b.userId} className="balance"><span>{b.name}</span><strong className={b.balance<0?'negative':'positive'}>{money(b.balance)}</strong></div>)}</div></>}</section><section className="invite-card"><span className="overline">MELHOR JUNTO</span><h3>Chame a turma!</h3><p>Compartilhe o convite para que seus amigos participem do plano.</p><button className="secondary full" onClick={()=>void copyLink()}><Copy size={17}/> Copiar link de convite</button><small>O convidado precisa criar uma conta gratuita.</small></section></aside></div></>:null}
  </main><footer className="footer"><div className="container"><div className="brand small"><IconMark/> Perto<span className="dot">.</span></div><span>Feito para simplificar os momentos que importam. ✳</span><small>Versão MVP • 2026</small></div></footer></>;
}
