import {createContext,useEffect,useState} from 'react'
import {ArrowLeftRight,Check,CheckCircle2,ChevronRight,Globe2,Monitor,Pencil,Plus,Radio,RefreshCw,Usb,Wifi,Signal,LoaderCircle} from 'lucide-react'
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
 const [confirm,ask]=useState<Saved>()
 const [name,edit]=useState('')
 const [refresh,busy]=useState(false)
 useEffect(()=>{
  const resume=()=>send('browseHosts',{value:!document.hidden})
  resume()
  const timer=setInterval(resume,60000)
  document.addEventListener('visibilitychange',resume)
  return()=>{document.removeEventListener('visibilitychange',resume);clearInterval(timer);send('browseHosts',{value:false})}
 },[])
 const selected=p.status==='online'?p.selected:''
 const saved=[...p.saved].sort((a,b)=>Number(b.id===selected)-Number(a.id===selected)||(b.used||0)-(a.used||0)||a.name.localeCompare(b.name,'vi'))
 const nearby=p.hosts.filter((h,i,all)=>!saved.some(s=>s.id===h.id)&&all.findIndex(other=>other.id===h.id)===i)
 function connect(id:string,via:string){
   if(blocked)return
   if(selected===id&&via===p.mode){close();return}
   if(changePc(id,via))close()
 }
 if(confirm)return <Sheet title="Kiểm tra qua Internet?" close={()=>ask(undefined)} icon={<Signal/>}>
   <p>Kiểm tra <b>{confirm.alias||confirm.name}</b> một lần trên mạng tính phí. PC đang dùng vẫn được giữ kết nối.</p>
   <div className="sheet-buttons"><Button onClick={()=>ask(undefined)}>Hủy</Button>
     <Button className="primary" onClick={()=>{send('checkHost',{id:confirm.id,confirmed:true});ask(undefined)}}>Kiểm tra một lần</Button></div>
 </Sheet>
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
   <GroupTitle extra={<IconButton label="Tìm PC ở gần" onClick={()=>{busy(true);send('browseHosts',{value:true,refresh:true});setTimeout(()=>busy(false),1500)}}><RefreshCw className={refresh?'spin':''}/></IconButton>}>Đã ghép · {saved.length}</GroupTitle>
   {blocked&&<p className="pc-warning">Hãy hoàn tất thao tác nguồn trước khi đổi PC.</p>}
   {saved.map(d=>{
     const active=d.id===selected,seen=p.hosts.filter(h=>h.id===d.id)
     const wifi=seen.some(h=>h.via==='wifi'),usb=seen.some(h=>h.via==='usb')
     const label=d.alias||d.name
     const suffix=saved.filter(s=>(s.alias||s.name)===label).length>1?' · '+d.id.slice(-5):''
     const probe=d.presence
     const state=active?'active':probe?.state
     const info=active?'Đang dùng · '+transport(p.via):
       state==='online'?'Trực tuyến · '+transport(probe!.via):
       state==='checking'?'Đang kiểm tra…':
       state==='nearby'?'Ở gần · Chưa xác minh':
       state==='budget'?'Tạm dừng mạng tính phí':
       state==='metered'?'Kiểm tra Internet':
       state==='unreachable'?'Chưa liên lạc được':
       [wifi?'Wi-Fi ở gần':'',usb?'Đã cắm USB':'',d.available?'Đã bật Internet':''].filter(Boolean).join(' · ')||'Chưa thấy trong mạng'
     return <section className={'pc-choice'+(active?' here':'')} key={d.id}>
       <div className="pc-heading">
        <span className="pc-choice-icon">{active?<CheckCircle2/>:<Monitor/>}</span>
        {state==='metered'&&d.available?<button type="button" className="probe-metered" aria-label={'Kiểm tra '+label+' qua Internet'} onClick={()=>ask(d)}>
         <b>{label}{suffix}</b><small className="pc-presence metered"><Signal/>{info}<ChevronRight/></small>
        </button>:<div><b>{label}{suffix}</b><small className={'pc-presence '+(state||'')} aria-live="polite">
          {state==='checking'?<LoaderCircle className="spin"/>:state&&<i aria-hidden/>}{info}</small></div>}
        <IconButton label={'Đặt tên '+label} onClick={()=>{edit(d.alias||'');setRename(d)}}><Pencil/></IconButton>
       </div>
       <div className="pc-routes host-routes">{routes.map(([key,title,Icon])=>{
         if(key==='remote'&&!d.available||key==='usb'&&!usb&&!(active&&p.via==='usb'))return null
         const current=active&&p.mode===key
         return <button key={key} type="button" aria-label={label+suffix+' qua '+title} aria-pressed={current}
           disabled={blocked||state==='budget'&&key==='remote'} onClick={()=>connect(d.id,key)}><Icon/>{title}</button>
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
