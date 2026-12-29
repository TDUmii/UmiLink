import {useContext,useEffect,useRef,useState,type ButtonHTMLAttributes,type PointerEvent} from 'react'
import {Archive,ArchiveRestore,Check,CheckCheck,Circle,CheckCircle2,Copy,ListChecks,LoaderCircle,MessageSquare,Pin,PinOff,Trash2,X} from 'lucide-react'
import {ThreadJobs} from './ThreadJobs'
import {Button,IconButton,Row,Sheet,Switch} from './Shared'
import {useThreadPins} from './pins'
import {copy,mobile,senderForPc,uid,usePackets,type Thread} from './link'

type Choice=Thread&{project:string}
type Action='archive'|'unarchive'|'delete'
const maximum=50
const labels={archive:'Lưu trữ',unarchive:'Khôi phục',delete:'Xóa'}
type Result={thread:string;project:string;error:string}
type Pending={rid:string;action:Action;items:Choice[]}
export type ThreadActions=ReturnType<typeof useThreadActions>

export function useThreadActions(visible:boolean,allowed:boolean,busy:Set<string>,open:(row:Choice)=>void,host:string){
 const jobs=useContext(ThreadJobs)
 const [alert,setAlert]=useState(true)
 const send=senderForPc(host)
 const pins=useThreadPins(host)
 const [selection,set]=useState<Choice[]>([]),[multi,mode]=useState(false)
 const [view,show]=useState<''|'menu'|'confirm'|'progress'|'result'>('')
 const [finished,count]=useState(0),[results,report]=useState<Result[]>([]),[notice,notify]=useState('')
 const request=useRef<Pending|undefined>(undefined),timer=useRef(0),note=useRef(0)
 const hold=useRef<{id:string;x:number;y:number;timer:number}|undefined>(undefined)
 const release=useRef(false),suppress=useRef(''),selected=new Set(selection.map(t=>t.id)),first=selection[0],archived=!!first?.archived
 const moving=archived?'unarchive':'archive'
 function cancelHold(){clearTimeout(hold.current?.timer);hold.current=undefined}
 function reset(){
   cancelHold();mode(false);set([]);show('');report([]);count(0);setAlert(true)
 }
 function hint(text:string){clearTimeout(note.current);notify(text);note.current=window.setTimeout(()=>notify(''),3800)}
 function menu(t:Choice){
  if(request.current||!visible)return
  clearTimeout(note.current);notify('');cancelHold();release.current=true;suppress.current=t.id;set([t]);show('menu')
 }
 function toggle(t:Choice){
   if(!!t.archived!==archived&&selection.length)return
   if(selected.has(t.id)){set(selection.filter(x=>x.id!==t.id));return}
   if(selection.length>=maximum){hint('Mỗi lần chọn tối đa '+maximum+' hội thoại.');return}
   set([...selection,t])
 }
 function bind(t:Choice):ButtonHTMLAttributes<HTMLButtonElement>{
   return {
    onPointerDown:e=>{
      cancelHold();suppress.current=''
      if(!e.isPrimary||e.button!==0||multi||!visible)return
      hold.current={id:t.id,x:e.clientX,y:e.clientY,timer:window.setTimeout(()=>menu(t),480)}
    },
    onPointerMove:(e:PointerEvent<HTMLButtonElement>)=>{
      const h=hold.current
      if(h&&Math.hypot(e.clientX-h.x,e.clientY-h.y)>9)cancelHold()
    },
    onPointerUp:cancelHold,onPointerCancel:cancelHold,onPointerLeave:cancelHold,
    onContextMenu:e=>{e.preventDefault();if(!multi&&view==='')menu(t)},
    onClick:e=>{
      cancelHold()
      if(suppress.current===t.id&&e.detail!==0){suppress.current='';return}
      suppress.current=''
      if(request.current||view)return
      if(multi)toggle(t);else open(t)
    },
    'aria-pressed':multi?selected.has(t.id):undefined,
    'aria-haspopup':multi?undefined:'dialog'
   }
 }
 const mark=(id:string)=>multi?(selected.has(id)?<CheckCircle2 className="choice-on"/>:<Circle/>):null
 const allPinned=selection.length>0&&selection.every(t=>pins.has(t.id))
 function pinSelected(){
   if(archived||!visible||!selection.length||request.current||!pins.enabled)return
   const problem=pins.change(selection.map(t=>t.id),!allPinned)
   reset()
   hint(problem||((allPinned?'Đã bỏ ghim ':'Đã ghim ')+selection.length+' hội thoại'))
 }
 function watch(rid:string){
  clearTimeout(timer.current)
  timer.current=window.setTimeout(()=>{
   if(request.current?.rid!==rid)return
   request.current=undefined;reset();hint('Chưa xác nhận được kết quả. Hãy làm mới danh sách.')
  },48000)
 }
 function submit(action:Action){
   if(!allowed||!visible||request.current||!selection.length||action==='delete'&&view!=='confirm')return
   const items=selection.map(t=>({thread:t.id,project:t.project,updated:t.updated,archived:!!t.archived}))
   if(jobs.enabled){
      if(jobs.submit(action,items,alert&&jobs.canNotify))reset()
      else hint('PC đang xác nhận danh sách trước. Hãy chờ một chút.')
      return
   }
   const rid=uid()
   request.current={rid,action,items:selection}
   count(0);show('progress');watch(rid)
   send('manageThreads',{action,rid,items,
     ...(action==='delete'?{confirmed:true,count:selection.length}:{})})
 }
 useEffect(()=>()=>{cancelHold();clearTimeout(timer.current);clearTimeout(note.current)},[])
 useEffect(()=>{
   if(!visible||!allowed){
     cancelHold();suppress.current=''
     if(!request.current)reset()
   }
   if(!visible){notify('');clearTimeout(note.current)}
 },[visible,allowed])
 useEffect(()=>{
   // On Android a long touch can synthesize a click on the newly opened
   // sheet (including Delete). Only a fresh contact may activate the menu.
   const fresh=()=>{release.current=false}
   const released=(e:TouchEvent)=>{if(release.current&&e.cancelable)e.preventDefault()}
   const protect=(e:MouseEvent)=>{if(release.current&&e.detail>0){release.current=false;e.stopImmediatePropagation();e.preventDefault()}}
   document.addEventListener('pointerdown',fresh,true)
   document.addEventListener('touchend',released,{capture:true,passive:false})
   document.addEventListener('click',protect,true)
   return()=>{document.removeEventListener('pointerdown',fresh,true);document.removeEventListener('touchend',released,true);document.removeEventListener('click',protect,true)}
 },[])
 useEffect(()=>{
   const clear=()=>{cancelHold();if(document.hidden&&!request.current)reset()}
   document.addEventListener('visibilitychange',clear)
   return()=>document.removeEventListener('visibilitychange',clear)
 },[])
 usePackets(p=>{
    const req=request.current
    if(!req||p.rid!==req.rid)return
    if(p.kind==='threadProgress'){count(p.finished);watch(req.rid);return}
    if(p.kind!=='threadResult'&&p.kind!=='error')return
    clearTimeout(timer.current);request.current=undefined
    const bad:Result[]=req.items.map(t=>{
      const line=p.results?.find((r:Result)=>r.thread===t.id&&r.project===t.project)
      return line||{thread:t.id,project:t.project,error:p.message||'Chưa có xác nhận từ PC.'}
    }).filter(t=>t.error)
    if(!bad.length||!visible){
      reset()
      if(visible)hint((req.action==='archive'?'Đã lưu trữ':req.action==='unarchive'?'Đã khôi phục':'Đã xóa')+' '+req.items.length+' hội thoại')
    }else{report(bad);count(req.items.length-bad.length);show('result')}
 })
 function toolbar(rows:Choice[]){
   if(!multi)return jobs.shortcut
   const all=rows.slice(0,maximum),checked=all.length>0&&all.every(r=>selected.has(r.id))
   return <div className="thread-selection">
     <div className="selection-top">
      <IconButton className="end-selection" label="Hủy chọn" onClick={reset}><X/></IconButton>
      <strong>Đã chọn {selection.length}</strong>
      <button className="check-many" disabled={!all.length} onClick={()=>set(checked?[]:all)}>{checked?'Bỏ chọn':rows.length>maximum?'Chọn 50 đầu':'Chọn tất cả'}</button>
     </div>
     <div className="selection-actions">
      {pins.enabled&&!archived&&<Button className="pin-group" disabled={!selection.length} onClick={pinSelected}>{allPinned?<PinOff/>:<Pin/>}{allPinned?'Bỏ ghim':'Ghim'}</Button>}
      <Button disabled={!selection.length} onClick={()=>submit(moving)}>{archived?<ArchiveRestore/>:<Archive/>}{labels[moving]}</Button>
      <Button className="red" disabled={!selection.length} onClick={()=>show('confirm')}><Trash2/>Xóa</Button>
     </div>
   </div>
 }
 function close(){
   if(request.current){mode(false);show('');hint('PC vẫn đang xử lý. Danh sách sẽ cập nhật khi xong.');return}
   if(view==='confirm'){show(multi?'':'menu');return}
   reset()
 }
 const panel=visible&&view&&first?<Sheet title={view==='menu'?'Tùy chọn hội thoại':view==='confirm'?'Xóa '+selection.length+' hội thoại?':view==='progress'?'Đang cập nhật':'Kết quả thao tác'}
  icon={view==='confirm'?<Trash2/>:view==='menu'?<MessageSquare/>:view==='progress'?<LoaderCircle className="spin"/>:<ListChecks/>} close={close}>
  <div className="thread-menu">
    {view==='menu'?<>
     <b className="thread-option-name">{first.title}</b>
     {pins.enabled&&!archived&&<Row icon={allPinned?<PinOff/>:<Pin/>} color="blue" title={allPinned?'Bỏ ghim':mobile?'Ghim trên điện thoại':'Ghim trong Umi Link'} action={pinSelected}/>}
     {allowed?<><Row icon={<CheckCheck/>} color="violet" title="Chọn nhiều" action={()=>{mode(true);show('')}}/>
      {busy.has(first.id)?<div className="thread-busy"><LoaderCircle className="spin"/>Đang chạy · Chờ tác vụ kết thúc để quản lý</div>:<>
       <Row title={labels[moving]} icon={archived?<ArchiveRestore/>:<Archive/>} action={()=>submit(moving)}/>
       <Row title="Xóa hội thoại" className="red" icon={<Trash2/>} action={()=>show('confirm')}/>
      </>}
     </>:<p>Bật <b>Toàn quyền Codex</b> cho điện thoại này trong mục Thiết bị trên PC để quản lý hội thoại.</p>}
     <Row icon={<Copy/>} title="Sao chép tên" action={()=>{copy(first.title);reset()}}/>
    </>:view==='confirm'?<>
     <p>Hội thoại và các cuộc trò chuyện con sẽ bị xóa trên cả PC và điện thoại. Không thể hoàn tác.</p>
     {jobs.enabled&&<div className="batch-confirm">
       <b>PC sẽ tiếp tục khi bạn rời ứng dụng.</b>
       {mobile&&jobs.canNotify&&<div><span>Báo khi xong</span><Switch label="Báo khi xóa xong" value={alert} set={setAlert}/></div>}
       {mobile&&!jobs.canNotify&&<small>Xem kết quả trong Tác vụ nền khi kết nối lại.</small>}
     </div>}
     <ul className="thread-targets">{selection.map(t=><li key={t.id}>{t.title}</li>)}</ul>
     <div className="sheet-buttons"><Button onClick={close}>Hủy</Button><Button className="danger" onClick={()=>submit('delete')}><Trash2/>Xóa {selection.length} hội thoại</Button></div>
    </>:view==='progress'?<div className="thread-progress" role="status"><progress max={selection.length} value={finished}/>{finished} / {selection.length}</div>:
    <><div className="thread-completed"><Check/>Đã xử lý {finished} / {selection.length}</div>
     {results.map(r=><div className="thread-result" key={r.thread}><b>{selection.find(t=>t.id===r.thread)?.title}</b><p>{r.error}</p></div>)}
     <Button className="primary full" onClick={reset}>Đóng kết quả</Button></>}
  </div>
 </Sheet>:null
 return {multi,mark,bind,toolbar,reset,panel,pins,notice:visible&&!view&&notice?<div className="thread-notice" role="status">{notice}</div>:null}
}
