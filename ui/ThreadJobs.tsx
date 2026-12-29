import {createContext,useEffect,useRef,useState,type ReactNode} from 'react'
import {Archive,ArchiveRestore,Check,ChevronRight,CircleAlert,ClipboardList,LoaderCircle,RefreshCw,Square,Trash2,X} from 'lucide-react'
import {Button,IconButton,Sheet} from './Shared'
import {clock,date,senderForPc,uid,usePackets} from './link'

type Action='archive'|'unarchive'|'delete'
type Issue={index:number;title:string;code:string;error:string}
type Job={id:string;phase:string;action:Action;total:number;finished:number;success:number;problems:Issue[];complete:boolean;seen:boolean;sequence:number;created:number;changed:number;reason:string;uncertain:number}
type Item={thread:string;project:string;updated:number;archived:boolean}
type Submit=(action:Action,items:Item[],alert:boolean)=>boolean
type Context={enabled:boolean;shortcut:ReactNode;submit:Submit;canNotify:boolean}
export const ThreadJobs=createContext<Context>({enabled:false,shortcut:null,submit:()=>false,canNotify:false})
const active={archive:'Đang lưu trữ',unarchive:'Đang khôi phục',delete:'Đang xóa'}
const past={archive:'Đã lưu trữ',unarchive:'Đã khôi phục',delete:'Đã xóa'}
const verb={archive:'Lưu trữ',unarchive:'Khôi phục',delete:'Xóa'}
const icons={archive:Archive,unarchive:ArchiveRestore,delete:Trash2}
function summary(j:Job){
 if(j.phase==='waiting')return 'Đang đợi · '+verb[j.action]+' '+j.total+' hội thoại'
 if(j.phase==='stopping')return 'Đang dừng · '+j.finished+'/'+j.total
 if(!j.complete)return active[j.action]+' · '+j.finished+'/'+j.total
 if(j.success===j.total)return past[j.action]+' '+j.total+' hội thoại'
 return past[j.action]+' '+j.success+'/'+j.total+' · '+(j.phase==='stopped'?'Đã dừng':(j.total-j.success)+' cần xem')
}
function valid(j:Job){
 return j&&typeof j.id==='string'&&/^[0-9a-f-]{36}$/i.test(j.id)&&Object.prototype.hasOwnProperty.call(icons,j.action)&&
   Number.isInteger(j.total)&&j.total>=1&&j.total<=50&&Number.isInteger(j.success)&&Number.isInteger(j.finished)&&
   j.success>=0&&j.success<=j.finished&&j.finished<=j.total&&Number.isFinite(j.created)&&Number.isFinite(j.sequence)&&
   Array.isArray(j.problems)&&j.problems.length<=j.total&&j.problems.every(v=>!!v&&typeof v.error==='string'&&typeof v.title==='string')
}
type Props={host:string;online:boolean;enabled:boolean;canNotify:boolean;children:ReactNode}
export function ThreadJobCenter({host,online,enabled,canNotify,children}:Props){
 const send=senderForPc(host)
 const [jobs,setJobs]=useState<Job[]>([]),[panel,open]=useState(false),[expanded,expand]=useState('')
 const [flash,setFlash]=useState(''),[stopping,stop]=useState(''),[checking,check]=useState('')
 const [problem,warn]=useState(''),[pending,wait]=useState(false)
 const entries=useRef<Job[]>([]),shown=useRef(new Set<string>()),submitted=useRef(new Set<string>())
 const latestList=useRef(new Map<string,number>()),listId=useRef(''),acked=useRef(new Set<string>()),busyId=useRef(''),noticeTimer=useRef(0),retryTimer=useRef(0)
 const activeJob=jobs.find(j=>!j.complete)
 function refresh(){
   if(!online||!enabled)return
   latestList.current=new Map(entries.current.map(j=>[j.id,j.sequence]))
   listId.current=uid();send('threadJobs',{action:'list',rid:listId.current})
 }
 function brief(value:string,ms=6400){
    clearTimeout(noticeTimer.current);setFlash(value)
    noticeTimer.current=window.setTimeout(()=>setFlash(''),ms)
 }
 function mark(j:Job){
    if(j.seen||!j.complete||!online||!enabled||acked.current.has(j.id))return
    acked.current.add(j.id)
    send('threadJobs',{action:'seen',job:j.id,rid:uid()})
 }
 function announce(){
   if(document.hidden||!enabled||!online)return
   const incoming=entries.current.filter(j=>j.complete&&!j.seen&&!shown.current.has(j.id))
   if(!incoming.length)return
   for(const j of incoming){shown.current.add(j.id);mark(j)}
   const latest=incoming[0]
   if(panel){expand(latest.id);return}
   brief(incoming.length>1?incoming.length+' tác vụ đã hoàn tất · Xem kết quả':summary(latest),8900)
 }
 function merge(input:Job[],replace=false){
    const old=entries.current,updated=new Map((replace?[]:old).map(j=>[j.id,j]))
    for(const row of input){
       if(!valid(row))continue
       if(submitted.current.delete(row.id)){
         wait(!!submitted.current.size)
         if(!row.complete)brief(row.phase==='waiting'?'PC đã nhận · '+verb[row.action]+' '+row.total+' hội thoại':summary(row),3200)
       }
       const prev=old.find(j=>j.id===row.id)
       updated.set(row.id,prev&&prev.sequence>row.sequence?prev:row)
    }
    // A list can race a newer live update. Never drop an accepted, still
    // running job or regress an operation's sequence number.
    if(replace)for(const j of old)if(!updated.has(j.id)&&(!j.complete||latestList.current.get(j.id)!==j.sequence))updated.set(j.id,j)
    entries.current=[...updated.values()].sort((a,b)=>Number(a.complete)-Number(b.complete)||b.changed-a.changed).slice(0,8)
    if(shown.current.size>24||acked.current.size>24){
       const keep=new Set(entries.current.map(j=>j.id))
       for(const set of [shown.current,acked.current])for(const key of set)if(!keep.has(key))set.delete(key)
    }
    setJobs(entries.current);announce()
 }
 useEffect(()=>{
    if(!online||!enabled){
       acked.current.clear();busyId.current='';open(false);stop('');check('');setFlash('');clearTimeout(retryTimer.current)
       if(online&&!enabled){shown.current.clear();entries.current=[];setJobs([]);submitted.current.clear();wait(false)}
       return
    }
    refresh()
    const resume=()=>{if(!document.hidden)refresh()}
    document.addEventListener('visibilitychange',resume)
    return()=>document.removeEventListener('visibilitychange',resume)
 },[host,enabled,online])
 useEffect(()=>{
   if(!online||!enabled||(!activeJob&&!pending&&!checking))return
   const timer=window.setInterval(()=>{if(!document.hidden)refresh()},12000)
   return()=>clearInterval(timer)
 },[enabled,online,!!activeJob,pending,!!checking])
 useEffect(()=>()=>{clearTimeout(noticeTimer.current);clearTimeout(retryTimer.current)},[])
 function inspect(key=''){
   if(!online||!enabled)return
   warn('');stop('');setFlash('');open(true);expand(key||entries.current[0]?.id||'')
   for(const j of entries.current)mark(j)
   refresh()
 }
 usePackets(p=>{
    if(!enabled||!online||p.host&&p.host!==host)return
    if(p.kind==='focusJobs'){inspect(p.job);return}
    if(p.kind==='threadJobs'&&p.rid===listId.current&&Array.isArray(p.jobs)){
       merge(p.jobs,true)
       if(submitted.current.size&&!document.hidden){
          // Request status only. Never reissue an operation when the first acknowledgement is lost.
          clearTimeout(retryTimer.current)
          retryTimer.current=window.setTimeout(()=>{
             if(!submitted.current.size||!online||!enabled)return
             submitted.current.clear();wait(false);brief('PC chưa xác nhận. Kiểm tra Tác vụ nền trước khi chọn lại.')
          },8000)
       }
       return
    }
    if(p.kind==='threadJob'&&valid(p.job)){
       if(busyId.current&&p.rid===busyId.current){check('');stop('');busyId.current='';warn('')}
       merge([p.job]);return
    }
    if(p.kind!=='error')return
    if(p.rid===listId.current&&submitted.current.size){
       submitted.current.clear();wait(false);brief('Chưa đọc được xác nhận trên PC. Hãy kiểm tra Tác vụ nền.')
    }
    if(p.rid&&submitted.current.delete(p.rid)){wait(!!submitted.current.size);brief(p.message||'PC chưa nhận được yêu cầu.');refresh()}
    if(busyId.current&&p.rid===busyId.current){busyId.current='';check('');stop('');warn(p.message||'Chưa đọc được kết quả.')}
 })
 function submit(action:Action,items:Item[],alert:boolean){
   if(!enabled||!online||!items.length||submitted.current.size)return false
   const rid=uid()
   submitted.current.add(rid);wait(true)
   send('manageThreads',{action,items,rid,background:true,alert:action==='delete'&&alert,
     ...(action==='delete'?{confirmed:true,count:items.length}:{})})
   clearTimeout(retryTimer.current)
   retryTimer.current=window.setTimeout(()=>{if(submitted.current.has(rid))refresh()},4800)
   return true
 }
 function command(j:Job,action:'verify'|'stop'){
    if(!online||!enabled||busyId.current||pending)return
    if(action==='stop'&&stopping!==j.id){stop(j.id);return}
    warn('');const rid=busyId.current=uid()
    check(j.id);stop('');send('threadJobs',{action,rid,job:j.id})
    clearTimeout(retryTimer.current)
    retryTimer.current=window.setTimeout(()=>{
      if(busyId.current!==rid)return
      check('');busyId.current='';refresh();warn('PC vẫn đang kiểm tra. Mở lại để xem kết quả mới nhất.')
    },22000)
 }
 const latest=activeJob||jobs[0],showButton=enabled&&online&&!!(latest||pending||flash)
 const shortcut=showButton?<button type="button" className={'batch-shortcut'+(activeJob?' processing':'')} onClick={()=>inspect()} aria-label="Tác vụ nền">
   {activeJob||pending?<LoaderCircle className="spin"/>:latest&&latest.success!==latest.total?<CircleAlert/>:<ClipboardList/>}
   <span>{pending?'Đang gửi đến PC…':activeJob?summary(activeJob):'Tác vụ nền'}</span>
   {!activeJob&&!pending&&latest&&<small>{latest.success}/{latest.total}</small>}<ChevronRight/>
   {activeJob&&<i style={{width:(activeJob.finished*100/activeJob.total)+'%'}}/>}
 </button>:null
 function close(){open(false);stop('');warn('')}
 return <ThreadJobs.Provider value={{enabled:enabled&&online,submit,shortcut,canNotify}}>
  {children}
  {flash&&!panel&&online&&enabled&&<div className="batch-toast" role="status">
    <button type="button" onClick={()=>inspect()}><ClipboardList/><span>{flash}</span><ChevronRight/></button>
    <IconButton label="Ẩn kết quả tác vụ" onClick={()=>setFlash('')}><X/></IconButton>
  </div>}
  {panel&&enabled&&online&&<Sheet title="Tác vụ nền" icon={<ClipboardList/>} close={close}>
    <div className="batch-list">
    {problem&&<p className="batch-problem" role="alert">{problem}</p>}
    {pending&&<p role="status">Đang chờ PC nhận danh sách…</p>}
    {!jobs.length&&!pending&&<p>Chưa có kết quả trên PC này.</p>}
    {jobs.map(j=>{
       const Icon=icons[j.action],opened=expanded===j.id,remaining=j.total-j.finished
       return <section className="batch-entry" key={j.id}>
         <button type="button" className="batch-head" aria-expanded={opened} onClick={()=>{expand(opened?'':j.id);stop('')}}>
           <span className="batch-icon">{j.complete?j.success===j.total?<Check/>:<CircleAlert/>:<Icon/>}</span>
           <span><b>{summary(j)}</b><small>{date(j.created)} · {clock(j.created)}{j.complete?' · '+(j.phase==='stopped'?'Đã dừng':'Hoàn tất'):''}</small></span>
           <ChevronRight/>
         </button>
         {!j.complete&&<progress aria-label={'Tiến độ '+verb[j.action].toLowerCase()} value={j.finished} max={j.total}/>}
         {opened&&<div className="batch-detail">
          <div className="batch-count"><b>Thành công {j.success}</b>{!!j.problems.length&&<b>Cần xem {j.problems.length}</b>}{remaining>0&&<b>{j.complete?'Chưa xử lý':'Còn lại'} {remaining}</b>}</div>
          {j.reason&&<p>{j.reason==='restart'?'PC đã khởi động lại. Không tự chạy lại lệnh cũ.':j.reason==='user'?'Đã yêu cầu dừng sau mục đang xử lý.':j.reason==='access'?'Đã dừng do thay đổi quyền hoặc kết nối bị tạm dừng.':'PC bị gián đoạn. Các mục chưa xử lý được giữ nguyên.'}</p>}
          {j.problems.map(i=><div key={i.index} className="batch-issue"><b>{i.title||'Hội thoại số '+(i.index+1)}</b><p>{i.error}</p></div>)}
          {!j.complete&&j.phase!=='stopping'&&<Button className="full ghost" disabled={!!checking||pending} onClick={()=>command(j,'stop')}><Square/>{stopping===j.id?'Xác nhận dừng phần còn lại':'Dừng phần còn lại'}</Button>}
          {j.complete&&j.uncertain>0&&<Button className="full ghost" disabled={!!checking||pending} onClick={()=>command(j,'verify')}><RefreshCw className={checking===j.id?'spin':''}/>{checking===j.id?'Đang đối chiếu…':'Kiểm tra lại kết quả'}</Button>}
         </div>}
       </section>
    })}
    {(activeJob||pending)&&<p className="batch-foot">Giữ Umi Link mở trên PC. Có thể rời màn hình này.</p>}
    </div>
  </Sheet>}
 </ThreadJobs.Provider>
}
