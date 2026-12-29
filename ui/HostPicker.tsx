import {createContext,useEffect,useState} from 'react'
import {ArrowLeftRight,Check,CheckCircle2,ChevronRight,Globe2,Monitor,Pencil,Plus,Radio,RefreshCw,Usb,Wifi} from 'lucide-react'
import {Button,GroupTitle,IconButton,Sheet} from './Shared'
import {send,transport,type Phone} from './link'

export const PcPicker=createContext<(()=>void)|null>(null)
type Saved=Phone['saved'][number]
const routes=[['wifi','Wi-Fi',Wifi],['remote','Internet',Globe2],['usb','USB',Usb],['auto','Tự động',Radio]] as const
export function changePc(id:string,via:string){
 if(!window.dispatchEvent(new Event('umi-before-switch',{cancelable:true})))return false
 send('connect',{id,via});return true
}

export function HostPicker({phone:p,close,add,blocked}:{phone:Phone;close:()=>void;add:()=>void;blocked:boolean}){
 const [rename,setRename]=useState<Saved>()
 const [name,edit]=useState('')
 const [refresh,busy]=useState(false)
 useEffect(()=>{
  send('browseHosts',{value:true})
  const timer=setInterval(()=>send('browseHosts',{value:true}),60000)
  return()=>{clearInterval(timer);send('browseHosts',{value:false})}
 },[])
 const selected=p.status==='online'?p.selected:''
 const saved=[...p.saved].sort((a,b)=>Number(b.id===selected)-Number(a.id===selected)||(b.used||0)-(a.used||0)||a.name.localeCompare(b.name,'vi'))
 const nearby=p.hosts.filter((h,i,all)=>!saved.some(s=>s.id===h.id)&&all.findIndex(other=>other.id===h.id)===i)
 function connect(id:string,via:string){
   if(blocked)return
   if(selected===id&&via===p.mode){close();return}
   if(changePc(id,via))close()
 }
 if(rename)return <Sheet title="Tên trên điện thoại" close={()=>setRename(undefined)} icon={<Pencil/>}>
   <div className="pc-rename">
    <label htmlFor="umi-alias">{rename.name}</label>
    <input id="umi-alias" autoFocus className="field" value={name} maxLength={32} placeholder="Máy nhà, Cơ quan…" onChange={e=>edit(e.target.value)}/>
    <div className="sheet-buttons"><Button onClick={()=>setRename(undefined)}>Hủy</Button>
      <Button className="primary" onClick={()=>{send('hostAlias',{id:rename.id,name:name.trim()});setRename(undefined)}}><Check/>Lưu tên</Button></div>
   </div>
 </Sheet>
 return <Sheet title="Chọn máy tính" close={close} icon={<ArrowLeftRight/>}>
  <div className="host-picker">
   <GroupTitle extra={<IconButton label="Tìm PC ở gần" onClick={()=>{busy(true);send('browseHosts',{value:true});setTimeout(()=>busy(false),1500)}}><RefreshCw className={refresh?'spin':''}/></IconButton>}>Đã ghép · {saved.length}</GroupTitle>
   {blocked&&<p className="pc-warning">Hãy hoàn tất thao tác nguồn trước khi đổi PC.</p>}
   {saved.map(d=>{
     const active=d.id===selected,seen=p.hosts.filter(h=>h.id===d.id)
     const wifi=seen.some(h=>h.via==='wifi'),usb=seen.some(h=>h.via==='usb')
     const label=d.alias||d.name
     const suffix=saved.filter(s=>(s.alias||s.name)===label).length>1?' · '+d.id.slice(-5):''
     const info=active?'Đang dùng · '+transport(p.via):[wifi?'Wi-Fi ở gần':'',usb?'Đã cắm USB':'',d.available?'Đã bật Internet':''].filter(Boolean).join(' · ')||'Chưa thấy trong mạng'
     return <section className={'pc-choice'+(active?' here':'')} key={d.id}>
       <div className="pc-heading">
        <span className="pc-choice-icon">{active?<CheckCircle2/>:<Monitor/>}</span>
        <div><b>{label}{suffix}</b><small>{info}</small></div>
        <IconButton label={'Đặt tên '+label} onClick={()=>{edit(d.alias||'');setRename(d)}}><Pencil/></IconButton>
       </div>
       <div className="pc-routes">{routes.map(([key,title,Icon])=>{
         if(key==='remote'&&!d.available||key==='usb'&&!usb&&!(active&&p.via==='usb'))return null
         const current=active&&p.mode===key
         return <button key={key} type="button" aria-label={label+suffix+' qua '+title} aria-pressed={current}
           disabled={blocked} onClick={()=>connect(d.id,key)}><Icon/>{title}</button>
       })}</div>
     </section>
   })}
   {!!nearby.length&&<GroupTitle>PC ở gần</GroupTitle>}
   {nearby.map(h=><button type="button" key={h.id} className="nearby-pc" disabled={blocked} onClick={()=>connect(h.id,h.via)}>
    <Monitor/><span>{h.name}<small>{transport(h.via)} · Cần ghép đôi</small></span><ChevronRight/>
   </button>)}
   <Button className="full add-pc" disabled={blocked} onClick={add}><Plus/>Ghép PC khác</Button>
  </div>
 </Sheet>
}
