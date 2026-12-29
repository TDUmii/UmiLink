import {useContext,useEffect,useRef,type ReactNode} from 'react'
import {AlarmClock,Check,ChevronDown,ChevronRight,FolderClosed,FolderOpen,MessageSquare,MoreHorizontal,Search,Settings2,SquarePen,SquareTerminal,Usb,Wifi,X} from 'lucide-react'
import {MonitorMenu} from './Monitor'
import {PowerShortcut} from './Computer'
import {PcPicker} from './HostPicker'
import {ArrowLeftRight,Globe2,MonitorDot} from 'lucide-react'
import {IconButton,Dot} from './Shared'
import {ms,transport,type Phone,type Project} from './link'

type DrawerProps={
 open:boolean;visible:boolean;setOpen:(v:boolean)=>void;phone:Phone;children:ReactNode;body:ReactNode
 settings:()=>void;connection:()=>void;replies:()=>void;create:()=>void;pending:number;schedules?:()=>void;scheduled:number
}
type Gesture={x:number;y:number;time:number;dragging:boolean;start:number;fraction:number}
export function PhoneDrawer({open,visible,setOpen,phone,children,body,settings,connection,replies,create,pending,schedules,scheduled}:DrawerProps){
 const switcher=useContext(PcPicker),monitor=useContext(MonitorMenu)
 const ref=useRef<HTMLDivElement>(null),panel=useRef<HTMLElement>(null),shade=useRef<HTMLButtonElement>(null)
 const action=useRef(setOpen);action.current=setOpen
 useEffect(()=>{
   const root=ref.current,overlay=shade.current,drawer=panel.current
   if(!root||!drawer||!overlay||!visible)return
   let gesture:Gesture|undefined
   function reset(){
     if(!drawer||!overlay||!root)return
     root.classList.remove('swiping')
     drawer.style.removeProperty('transform');overlay.style.removeProperty('opacity')
     gesture=undefined
   }
   const down=(ev:TouchEvent)=>{
     if(ev.touches.length!==1||document.querySelector('.scrim')||window.getSelection()?.isCollapsed===false){reset();return}
     const {clientX:x,clientY:y}=ev.touches[0]
     const target=ev.target as HTMLElement
     if(target.closest('textarea,input,select,[contenteditable="true"],.composer,.option-list,.code-block,.table-scroll,pre,.no-drawer-swipe'))return
     gesture={x,y,time:performance.now(),dragging:false,start:open?1:0,fraction:open?1:0}
   }
   const move=(ev:TouchEvent)=>{
     if(!gesture||!drawer||!overlay||!root)return
     if(ev.touches.length!==1){reset();return}
     const dx=ev.touches[0].clientX-gesture.x,dy=ev.touches[0].clientY-gesture.y
     if(!gesture.dragging){
       if(Math.abs(dy)>Math.abs(dx)&&Math.abs(dy)>5){reset();return}
       if(Math.abs(dx)<9||Math.abs(dx)<Math.abs(dy)*1.4)return
       if((open&&dx>0)||(!open&&dx<0)){reset();return}
       gesture.dragging=true
       root.classList.add('swiping')
       if(document.activeElement instanceof HTMLInputElement||document.activeElement instanceof HTMLTextAreaElement)document.activeElement.blur()
     }
     if(ev.cancelable)ev.preventDefault()
     gesture.fraction=Math.min(1,Math.max(0,gesture.start+dx/drawer.offsetWidth))
     drawer.style.transform='translate3d('+((gesture.fraction-1)*100)+'%,0,0)'
     overlay.style.opacity=String(gesture.fraction)
   }
   const up=(ev:TouchEvent)=>{
     if(gesture?.dragging){
       if(ev.cancelable)ev.preventDefault()
       const delta=gesture.fraction-gesture.start
       const flick=Math.abs(delta)*drawer.offsetWidth/Math.max(1,performance.now()-gesture.time)>.42
       const change=Math.abs(delta)*drawer.offsetWidth>=Math.min(70,drawer.offsetWidth*.22)||flick&&Math.abs(delta)*drawer.offsetWidth>=28
       const next=change?!open:open
       if(change)action.current(next)
       root.classList.toggle('drawer-open',next)
     }
     reset()
   }
   root.addEventListener('touchstart',down,{passive:true})
   root.addEventListener('touchmove',move,{passive:false})
   root.addEventListener('touchend',up,{passive:false})
   root.addEventListener('touchcancel',reset)
   return()=>{reset();root.removeEventListener('touchstart',down);root.removeEventListener('touchmove',move);root.removeEventListener('touchend',up);root.removeEventListener('touchcancel',reset)}
 },[open,visible])
 const choose=(next:()=>void)=>{setOpen(false);next()}
 return <div className={'phone-chat'+(open?' drawer-open':'')} ref={ref}>
    <div className="phone-thread" inert={open}>{body}</div>
    <button type="button" className="side-dim" ref={shade} title="Đóng thanh bên" aria-label="Đóng thanh bên" aria-hidden={!open} tabIndex={-1} onClick={()=>setOpen(false)}/>
    <aside className="phone-drawer" aria-label="Thanh bên Codex" aria-hidden={!open} ref={panel} inert={!open}>
      <div className="drawer-title"><div className="codex-brand"><SquareTerminal/>Codex</div>
        <div className="grow"/>
        {switcher&&<IconButton label="Đổi máy tính" className="switch-pc" onClick={()=>choose(switcher)}><ArrowLeftRight/></IconButton>}
        <IconButton label="Đóng danh sách" onClick={()=>setOpen(false)}><X/></IconButton>
      </div>
      <div className="drawer-actions">
        <button onClick={create}><SquarePen/>Trò chuyện mới</button>
        {schedules&&<IconButton label="Tin nhắn đã hẹn" className="agenda-key" onClick={()=>choose(schedules)}><AlarmClock/>{scheduled>0&&<i>{scheduled}</i>}</IconButton>}
      </div>
      {pending>0&&<button className="drawer-pending" onClick={()=>choose(replies)}><MessageSquare/>Cần phản hồi<span>{pending}</span><ChevronRight/></button>}
      {children}
      <div className="drawer-foot">
       <button className="drawer-host" onClick={()=>choose(connection)}>
        <span className="drawer-avatar">{phone.via==='usb'?<Usb/>:phone.via==='remote'?<Globe2/>:<Wifi/>}<Dot on/></span>
        <span><b>{phone.alias||phone.host||'Máy tính'}</b><small>{transport(phone.via)}{phone.stats?.rtt!=null?' · '+ms(phone.stats.rtt)+' ms':''}</small></span>
       </button>
       {monitor&&<IconButton label="Theo dõi PC" onClick={()=>choose(monitor)}><MonitorDot/></IconButton>}
       <PowerShortcut/>
       <IconButton label="Cài đặt" onClick={()=>choose(settings)}><Settings2/></IconButton>
      </div>
    </aside>
 </div>
}
export function MobileBar({title,model,drawerOpen,pickModel,newChat,actions,hasWork,canPick,shared}:{shared:boolean;title:string;model:string;drawerOpen:()=>void;pickModel:()=>void;newChat:()=>void;actions:()=>void;hasWork:boolean;canPick:boolean}){
 return <div className="talk-bar codex-mobile-bar">
   <IconButton label="Mở thanh bên" className="drawer-key" onClick={drawerOpen}>
    <svg viewBox="0 0 24 24" width="25" height="25" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" aria-hidden><path d="M3.5 7.8h16M3.5 16.1h10.3"/></svg>
    {hasWork&&<Dot/>}
   </IconButton>
   <button className="chat-model-title" aria-label={shared?'Thông tin phiên Codex PC':'Chọn mô hình Codex'} onClick={pickModel} disabled={!canPick}>
    <b>{title&&model&&!shared?model:'Codex'}<ChevronDown/></b>{(title||model)&&<small>{title||model}</small>}
   </button>
   <div className="grow"/>
   <IconButton label="Cuộc trò chuyện mới" onClick={newChat}><SquarePen/></IconButton>
   <IconButton label="Tùy chọn hội thoại" onClick={actions}><MoreHorizontal/></IconButton>
 </div>
}
export function FolderChip({project,choose}:{project?:Project;choose:()=>void}){
 return <button className="chat-folder" onClick={choose} aria-label="Chọn dự án làm việc"><FolderClosed/><span>{project?.name||'Chọn dự án'}</span><ChevronDown/></button>
}
export function ProjectChooser({projects,active,select,desktopChat}:{projects:Project[];active:string;select:(id:string)=>void;desktopChat:boolean}){
 const field=useRef<HTMLInputElement>(null),list=useRef<HTMLDivElement>(null),empty=useRef<HTMLParagraphElement>(null)
 function filter(query:string){
  const norm=(s:string)=>s.toLocaleLowerCase('vi-VN').normalize('NFD').replace(/\p{M}/gu,'').replaceAll('đ','d')
  let count=0
  list.current?.querySelectorAll('button').forEach(b=>{b.hidden=!norm(b.innerText||b.textContent||'').includes(norm(query.trim()));if(!b.hidden)count++})
  if(empty.current)empty.current.hidden=count>0
 }
 return <>
    <div className="search-row project-search"><Search/><input ref={field} type="search" placeholder="Tìm dự án…" aria-label="Tìm dự án" onChange={e=>filter(e.target.value)}/></div>
    <div ref={list} className="phone-projects scroll">
     {projects.slice().sort((a,b)=>Number(b.id===active)-Number(a.id===active)).map(p=>
       <button key={p.id} className={active===p.id?'is-current':''} onClick={()=>select(p.id)}><FolderOpen/><span><b>{p.name}</b><small>{desktopChat?'Theo quyền Codex PC':p.write?'Được sửa tệp':'Chỉ đọc tệp'}</small></span>{active===p.id?<Check/>:<ChevronRight/>}</button>)}
     <p ref={empty} className="empty-text" hidden={!!projects.length}>{projects.length?'Không tìm thấy dự án.':'Hãy chia sẻ thư mục trong Umi Link trên PC.'}</p>
    </div>
 </>
}
