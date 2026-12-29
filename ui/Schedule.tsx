import {useEffect,useRef,useState} from 'react'
import {AlarmClock,ArrowLeft,CalendarDays,Check,ChevronRight,Clock3,LoaderCircle,Monitor,PenLine,Send,Trash2} from 'lucide-react'
import {Button,ErrorBox,IconButton,Sheet} from './Shared'
import {clock,date,send,uid,usePackets} from './link'

type Entry={id:string;thread:string;project:string;title:string;preview:string;due:number;state:string;revision:string;changed?:number;sent?:number}
type Target={thread:string;project:string;title:string}
const pad=(v:number)=>String(v).padStart(2,'0')
function day(d:Date){return d.getFullYear()+'-'+pad(d.getMonth()+1)+'-'+pad(d.getDate())}
function time(d:Date){return pad(d.getHours())+':'+pad(d.getMinutes())}
export function momentLabel(at:number){
 const t=new Date(),tomorrow=new Date(t);tomorrow.setDate(t.getDate()+1)
 const word=date(at)===date(+t)?'Hôm nay':date(at)===date(+tomorrow)?'Ngày mai':date(at)
 return word+' · '+clock(at)
}
const status:Record<string,string>={sending:'Đang gửi',queued:'PC đã nhận · Chờ Codex',accepted:'Codex đã nhận',steered:'Đã bổ sung vào lượt đang chạy',review:'Chưa xác nhận được',expired:'Lỡ hẹn · Chưa gửi',blocked:'Không gửi được'}
const delivered=(j:Entry)=>j.state==='accepted'||j.state==='steered'
export const pendingSchedule=(j:Entry)=>!delivered(j)
export function useSchedules(enabled:boolean){
 const [jobs,set]=useState<Entry[]>([]),[lastError,fail]=useState('')
 const history=useRef<Map<string,string>|undefined>(undefined),[receipt,showReceipt]=useState('')
 const list=useRef(''),timer=useRef(0)
 function reload(){
  if(!enabled)return
  list.current=uid()
  send('schedule',{action:'list',rid:list.current})
 }
 useEffect(()=>{if(enabled)reload();else{set([]);list.current='';fail('');history.current=undefined;showReceipt('')}
  return()=>clearTimeout(timer.current)
 },[enabled])
 usePackets(p=>{
  if(!enabled)return
  if(p.kind==='scheduleChanged'){clearTimeout(timer.current);timer.current=window.setTimeout(reload,130)}
  if(p.kind==='scheduled'&&(p.rid===list.current||p.saved)){
    const rows:Entry[]=p.rows||[]
    const old=history.current
    if(old)for(const row of rows){
      if(old.has(row.id)&&old.get(row.id)!==row.state&&row.state!=='waiting'&&row.state!=='sending'){
        showReceipt('Tin hẹn '+clock(row.due)+' · '+(status[row.state]||'Đã cập nhật'))
      }
    }
    history.current=new Map(rows.map(j=>[j.id,j.state]))
    set(rows);fail('')
  }
  if(p.kind==='error'&&p.rid===list.current)fail(p.message)
 })
 useEffect(()=>{
   if(!receipt)return
   const hide=window.setTimeout(()=>showReceipt(''),8500)
   return()=>window.clearTimeout(hide)
 },[receipt])
 return {jobs,reload,lastError,receipt}
}
interface Props{
 book:ReturnType<typeof useSchedules>;target:Target;draft:string;image:boolean;all:boolean
 close:()=>void;saved:(original:string,due:number)=>void;visit:(row:Entry)=>void
}
export function ScheduleSheet({book,target,draft,image,all,close,saved,visit}:Props){
 const scoped=book.jobs.filter(j=>j.thread===target.thread&&j.project===target.project)
 const rows=[...(all?book.jobs:scoped)].sort((a,b)=>Number(delivered(a))-Number(delivered(b))||(delivered(a)?b.due-a.due:a.due-b.due))
 const [view,show]=useState<'list'|'compose'>(all||(!draft.trim()&&rows.length)?'list':'compose')
 const [editing,edit]=useState<Entry>(),[remove,confirm]=useState('')
 const [text,setText]=useState(draft),[error,fail]=useState(''),[busy,wait]=useState(false)
 const [value,pick]=useState(()=>new Date(Math.ceil((Date.now()+15*60000)/60000)*60000))
 const [quick,mark]=useState(15)
 const pending=useRef<{rid:string;op:string;due:number;item?:Entry}|undefined>(undefined),timer=useRef(0)
 useEffect(()=>{book.reload();return()=>clearTimeout(timer.current)},[])
 function submit(op:string,item?:Entry){
  if(busy||pending.current)return
  const due=+value
  if(op==='save'&&(!text.trim()||text.length>12000)){fail('Nhập nội dung từ 1 đến 12.000 ký tự.');return}
  if(op==='save'&&(!Number.isFinite(due)||due<Date.now()+5000)){fail('Chọn giờ gửi sau thời điểm hiện tại.');return}
  if(op==='save'&&due>Date.now()+366*86400000){fail('Chọn một ngày trong vòng một năm tới.');return}
  const rid=uid()
  pending.current={rid,op,due,item};wait(true);fail('')
  timer.current=window.setTimeout(()=>{
    if(pending.current?.rid!==rid)return
    wait(false);pending.current=undefined;fail('PC chưa xác nhận. Kiểm tra danh sách trước khi thử lại.');book.reload()
  },19000)
  send('schedule',{action:op,rid,job:item?.id,revision:item?.revision,thread:item?.thread||target.thread,project:item?.project||target.project,...(op==='save'?{due,text:text.trim()}:{})})
 }
 usePackets(p=>{
  const req=pending.current
  if(!req||p.rid!==req.rid)return
  if(!['scheduled','scheduledDetail','error'].includes(p.kind))return
  clearTimeout(timer.current);pending.current=undefined;wait(false)
  if(p.kind==='error'){fail(p.message);book.reload();return}
  if(req.op==='detail'&&req.item&&p.kind==='scheduledDetail'&&p.id===req.item.id&&p.revision===req.item.revision){
   edit(req.item);setText(p.text);pick(new Date(req.item.due));mark(0);confirm('');show('compose')
  }else if(req.op==='save'&&p.kind==='scheduled'&&p.saved){
   if(!req.item)saved(draft,req.due)
   else{confirm('');show('list');edit(undefined)}
  }else if(req.op==='cancel'){confirm('');book.reload()}
 })
 function preset(minutes:number){
  const d=new Date()
  if(minutes===-1){d.setDate(d.getDate()+1);d.setHours(8,0,0,0)}
  else d.setTime(Math.ceil((Date.now()+minutes*60000)/60000)*60000)
  pick(d);mark(minutes);fail('')
 }
 function custom(iso:string){
  const d=new Date(iso)
  if(Number.isFinite(+d)){pick(d);mark(0);fail('')}
 }
 const header=view==='list'?'Tin nhắn đã hẹn':editing?'Sửa lịch gửi':'Hẹn gửi'
 const message=error||book.lastError
 return <Sheet title={header} icon={<AlarmClock/>} close={close}>
  <div className="schedule">
   {view==='list'?<>
    {!rows.length&&!message&&<div className="schedule-empty"><CalendarDays/><b>Chưa có tin hẹn gửi</b><p>Mở một cuộc trò chuyện rồi chạm Hẹn gửi.</p></div>}
    {rows.map(j=><div className="schedule-row" key={j.id}>
     <div className="across"><b className={delivered(j)?'color-mint':j.state==='waiting'||j.state==='queued'?'':'schedule-alert'}>{delivered(j)?<Check/>:<Clock3/>}{status[j.state]||momentLabel(j.due)}</b>
     {j.state!=='sending'&&<div className="flex">
      {['waiting','expired','blocked'].includes(j.state)&&<IconButton disabled={busy} label="Sửa lịch gửi" onClick={()=>submit('detail',j)}><PenLine/></IconButton>}
      <IconButton label="Xóa lịch gửi" disabled={busy} onClick={()=>confirm(remove===j.id?'':j.id)}><Trash2/></IconButton>
     </div>}</div>
     {all&&<button className="schedule-visit" onClick={()=>visit(j)}><span>{j.title}</span><ChevronRight/></button>}
     {j.state!=='waiting'&&<small className="schedule-time">Hẹn {momentLabel(j.due)}{delivered(j)&&j.changed?' · Xác nhận '+clock(j.changed):j.sent?' · Chuyển lúc '+clock(j.sent):''}</small>}
     {j.preview&&<p>{j.preview}</p>}
     {j.state==='expired'&&<small>PC không sẵn sàng đúng giờ. Chọn giờ mới để gửi.</small>}
     {j.state==='queued'&&<small>Chờ Codex ghi tin vào hội thoại. Xóa bản ghi này sẽ không hủy tin đã chuyển.</small>}
     {j.state==='review'&&<small>Chưa có xác nhận. Hãy xem trong chat trước khi gửi lại.</small>}
     {remove===j.id&&<div className="schedule-confirm"><Button disabled={busy} onClick={()=>confirm('')}>Giữ lại</Button><Button disabled={busy} className="danger" onClick={()=>submit('cancel',j)}>{j.state==='waiting'?'Hủy hẹn gửi':'Xóa khỏi danh sách'}</Button></div>}
    </div>)}
    {!all&&!image&&<Button className="full primary" disabled={busy} onClick={()=>{edit(undefined);setText(draft);preset(15);confirm('');show('compose')}}><AlarmClock/>Hẹn thêm tin</Button>}
   </>:<>
    <div className="schedule-target"><Monitor/><span>{editing?.title||target.title}</span></div>
    <textarea className="schedule-text field" aria-label="Nội dung hẹn gửi" rows={3} maxLength={12000} placeholder="Viết tin nhắn cho Codex…" value={text} disabled={busy} onChange={e=>{setText(e.target.value);fail('')}}/>
    <div className="schedule-quick">{[[5,'5 phút'],[15,'15 phút'],[60,'1 giờ'],[-1,'Mai 8h']].map(([n,title])=>
     <button key={n} type="button" disabled={busy} aria-pressed={quick===n} onClick={()=>preset(+n)}>{quick===n&&<Check/>}{title}</button>)}</div>
    <div className="schedule-fields">
     <label>Ngày gửi<input type="date" min={day(new Date())} aria-label="Ngày gửi" value={day(value)} disabled={busy} onChange={e=>custom(e.target.value+'T'+time(value))}/></label>
     <label>Giờ gửi<input aria-label="Giờ gửi" type="time" value={time(value)} disabled={busy} onChange={e=>custom(day(value)+'T'+e.target.value)}/></label>
    </div>
    {image&&!editing?<p className="schedule-alert">Tin hẹn chỉ hỗ trợ văn bản. Gỡ ảnh khỏi bản nháp trước khi đặt giờ.</p>:
     <p className="schedule-hint">PC cần bật và chạy Umi Link đúng giờ. Nếu lỡ hẹn, tin sẽ không tự gửi bù.</p>}
    <Button className="full primary schedule-save" disabled={busy||!text.trim()||text.length>12000||image&&!editing} onClick={()=>submit('save',editing)}>
     {busy?<LoaderCircle className="spin"/>:<Send/>}{editing?'Lưu lịch':'Hẹn gửi'} · {momentLabel(+value)}</Button>
    {(rows.length>0||all)&&<Button className="full ghost schedule-back" disabled={busy} onClick={()=>{fail('');confirm('');show('list')}}><ArrowLeft/>Đã hẹn ({rows.length})</Button>}
   </>}
   {message&&<ErrorBox text={message} action={()=>{fail('');book.reload()}} label="Kiểm tra lại"/>}
  </div>
 </Sheet>
}
