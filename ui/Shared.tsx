import {useEffect, useRef, useState, type ReactNode, type ButtonHTMLAttributes} from 'react'
import {Activity, Globe2, Check, ChevronRight, CircleAlert, Clock3, Copy, LockKeyhole, LoaderCircle, Minus, Square, Usb, Wifi, X} from 'lucide-react'
import {clock,copy,ms,send,splitCode,transport,type Peer,type Project} from './link'

export function Brand({mini=false}:{mini?:boolean}){
 return <div className="brand"><img src="mark.svg" alt="" draggable={false}/>{!mini&&<strong>Umi <span>Link</span></strong>}</div>
}
export function Button({className='',children,...props}:ButtonHTMLAttributes<HTMLButtonElement>){
 return <button type="button" className={'btn '+className} {...props}>{children}</button>
}
export function IconButton({label,children,className='',...props}:ButtonHTMLAttributes<HTMLButtonElement>&{label:string}){
 return <button type="button" title={label} aria-label={label} className={'icon-btn '+className} {...props}>{children}</button>
}
export function TitleBar({children}:{children?:ReactNode}){
 return <div className="titlebar"><div className="drag"/>{children}<div className="window-buttons">
  <IconButton label="Thu nhỏ" onClick={()=>send('window',{action:'min'})}><Minus/></IconButton>
  <IconButton label="Phóng to hoặc khôi phục" onClick={()=>send('window',{action:'max'})}><Square/></IconButton>
  <IconButton className="x" label="Đóng cửa sổ" onClick={()=>send('window',{action:'close'})}><X/></IconButton>
 </div></div>
}
export function Dot({on=true,pulse=false}:{on?:boolean;pulse?:boolean}){
 return <i className={'dot'+(on?' on':'')+(pulse?' pulse':'')}/>
}
export function Loader({text='Đang kết nối…'}:{text?:string}){
 return <div className="loader"><LoaderCircle className="spin" size={21}/>{text}</div>
}
export function Switch({value,set,label,disabled=false}:{value:boolean;set:(v:boolean)=>void;label:string;disabled?:boolean}){
 return <button type="button" className="switch" role="switch" aria-label={label} aria-checked={value} disabled={disabled} onClick={()=>set(!value)}><span/></button>
}
export function Sheet({title,children,close,wide=false,icon,compact=false}:{title:string;children:ReactNode;close:()=>void;wide?:boolean;icon?:ReactNode;compact?:boolean}){
 const ref=useRef<HTMLDivElement>(null)
 const closeAction=useRef(close);closeAction.current=close
 useEffect(()=>{
  function key(e:KeyboardEvent){
   if(e.key==='Escape'&&ref.current===Array.from(document.querySelectorAll('.scrim .sheet')).at(-1)){e.preventDefault();e.stopImmediatePropagation();closeAction.current()}
   if(e.key==='Tab'){
    const items=ref.current?.querySelectorAll<HTMLElement>('button:not([disabled]),input,textarea,select,[tabindex="0"]')
    if(!items||items.length===0)return
    const a=items[0],b=items[items.length-1]
    if(e.shiftKey&&document.activeElement===a){b.focus();e.preventDefault()}
    else if(!e.shiftKey&&document.activeElement===b){a.focus();e.preventDefault()}
   }
  }
  const last=document.activeElement
  document.addEventListener('keydown',key,true)
  ref.current?.focus()
  return()=>{document.removeEventListener('keydown',key,true);if(last instanceof HTMLElement)last.focus({preventScroll:true})}
 },[])
 return <div className="scrim" onClick={e=>{if(e.target===e.currentTarget)close()}}>
  <div className={'sheet'+(wide?' wide':'')+(compact?' compact-control':'')} role="dialog" aria-modal="true" aria-label={title} tabIndex={-1} ref={ref}>
    {!compact&&<div className="sheet-head">{icon}<h2>{title}</h2><IconButton label="Đóng" onClick={close}><X/></IconButton></div>}{children}
  </div></div>
}
export function ErrorBox({text,action,label='Thử lại'}:{text:string;action?:()=>void;label?:string}){
 return <div className="error-box"><CircleAlert size={18}/><span>{text}</span>{action&&<Button onClick={action}>{label}</Button>}</div>
}
export function Code({value}:{value:string}){return <div className="verify-code">{splitCode(value)}</div>}
export function CopyLine({text}:{text:string}){return <button type="button" className="copy-line mono" onClick={()=>copy(text)}>{text}<Copy size={14}/></button>}
export function Badge({via}:{via:string}){return <span className="tag">{via==='usb'?<Usb/>:via==='remote'?<Globe2/>:<Wifi/>}{transport(via)}</span>}
export function ProjectMode({project}:{project:Project}){return <span className={'tag permission'+(project.write?' write':'')}>{project.write?<Check/>:<LockKeyhole/>}{project.write?'Được sửa':'Chỉ đọc'}</span>}
export function ProgressLine({until}:{until:number}){
 const [time,setTime]=useState(Date.now())
 useEffect(()=>{const t=setInterval(()=>setTime(Date.now()),1000);return()=>clearInterval(t)},[])
 const s=Math.max(0,Math.ceil((until-time)/1000))
 return <small className="countdown mono"><Clock3/>{Math.floor(s/60)}:{String(s%60).padStart(2,'0')}</small>
}
export function GroupTitle({children,extra}:{children:ReactNode;extra?:ReactNode}){
 return <div className="group-title"><h3>{children}</h3>{extra}</div>
}
export function PageHeader({title,desc,children}:{title:string;desc?:string;children?:ReactNode}){
 return <header className="page-header"><div><h1>{title}</h1>{desc&&<p>{desc}</p>}</div>{children}</header>
}
export function Row({icon,title,sub,end,action,color='',className=''}:{icon:ReactNode;title:ReactNode;sub?:ReactNode;end?:ReactNode;action?:()=>void;color?:string;className?:string}){
 const contents=<><span className={'row-icon '+color}>{icon}</span><div className="grow row-text"><strong>{title}</strong>{sub&&<span>{sub}</span>}</div>{end||(action&&<ChevronRight className="chevron" size={17}/>)}</>
 return action?<button type="button" className={'row actionable '+className} onClick={action}>{contents}</button>:<div className={'row '+className}>{contents}</div>
}
function Spark({data}:{data:number[]}){
 const m=Math.max(5,...data)*1.1
 const points=data.map((n,i)=>[2+i*296/Math.max(1,data.length-1),62-55*n/m])
 const line=points.map(([x,y],i)=>(i===0?'M':'L')+x+' '+y).join(' ')
 const id='curve'+data.length
 return <svg className="spark" viewBox="0 0 300 66" preserveAspectRatio="none" aria-label="Đồ thị độ trễ thực tế">
  <defs><linearGradient id={id} x1="0" y1="0" x2="0" y2="1"><stop stopColor="var(--mint)" stopOpacity=".28"/><stop offset="1" stopColor="var(--mint)" stopOpacity="0"/></linearGradient></defs>
  {[8,34,62].map(n=><path key={n} d={'M0 '+n+'H300'} stroke="var(--line)" strokeDasharray="3 4"/>)}
  {data.length>1&&<><path d={line+' L298 66 H2Z'} fill={'url(#'+id+')'}/><path d={line} stroke="var(--mint)" strokeWidth="2" strokeLinejoin="round" strokeLinecap="round" vectorEffect="non-scaling-stroke" fill="none"/></>}
 </svg>
}
export function Latency({link,measure}:{link:Peer;measure:()=>void}){
 const m=link.measured
 return <div className="latency">
  <div className="flex across"><div><div className="subtle">Độ trễ khứ hồi</div><div className="rtt mono">{ms(link.rtt)} <small>ms</small></div></div>
   <Button className="thin" disabled={link.testing} onClick={measure}>{link.testing?<LoaderCircle className="spin"/>:<Activity/>}{link.testing?link.count+'/60':'Đo tốc độ'}</Button>
  </div>
  <Spark data={link.series}/>
  {m?<><div className="numbers">{[['Thấp nhất',m.min],['Trung vị',m.p50],['P95',m.p95]].map(([k,v])=><div key={k}><span>{k}</span><strong className="mono">{ms(+v)} <small>ms</small></strong></div>)}</div>
   <div className="fine">{m.n} mẫu qua {transport(m.via)} lúc {clock(m.at)}. </div></>:null}
 </div>
}
