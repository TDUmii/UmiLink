import {memo,useEffect,useLayoutEffect,useRef,useState,useCallback,type ReactNode} from 'react'
import Markdown from 'react-markdown'
import {Library} from './Library'
import {useThreadActions} from './ThreadActions'
import {assemblePage,type LastPage} from './LiveReader'
import {ScheduleSheet,useSchedules,momentLabel} from './Schedule'
import {ReplyStrip} from './Replies'
import {useReceiptChecks} from './receipts'
import {TurnControls,TurnSheet,useTurnOptions} from './TurnOptions'
import {ActivitySheet,timeline} from './Activity'
import {PhoneDrawer,MobileBar,FolderChip,ProjectChooser} from './PhoneChat'
import {AlarmClock,CalendarClock,Clock3,Monitor,Pin,FolderOpen,ImagePlus,Mic,ChevronUp,LockKeyhole} from 'lucide-react'
import {resizePhoto} from './photo'
import {MediaCards,MediaViewer,type MediaSelection} from './Media'
import {loadDraft,rememberDraft,removeDraft} from './drafts'
import {useComposerMenu,type Binding} from './ComposerMenu'
import {AtSign,Slash} from 'lucide-react'
import remarkGfm from 'remark-gfm'
import {ArrowDown, ArrowLeft, ArrowUp, ArrowUpRight, Check, ChevronDown, ChevronRight, Copy, FileSearch, FolderClosed, GitBranch, History, Layers3, LoaderCircle, MessageSquare, MoreHorizontal, Paperclip, Plus, RefreshCw, Search, Square, SquarePen, SquareTerminal, TextSearch, Usb, Wifi, X} from 'lucide-react'
import {ago,clock,copy,date,efforts,mobile,modelName,ms,senderForPc,transport,uid,usePackets,type State,type Part,type Thread,type Phone} from './link'
import {Button,ErrorBox,GroupTitle,IconButton,Loader,ProjectMode,Row,Sheet} from './Shared'

interface Props {desktopChat:boolean;state:State;visible:boolean;project:string;choose:(id:string)=>void;phone?:Phone;detail:boolean;setDetail:(v:boolean)=>void;online:boolean;manage:()=>void;connection:()=>void;openReply:(ticket?:string)=>void;settings:()=>void;quota?:ReactNode}
type QueueRow={client:string;text:string;canSteer?:boolean}
type Draft={rid:string;text:string;prev:string;project:string;time:number;image?:string;opened?:string;origin?:Thread;references?:Binding[]}
const newThread:Thread={id:'',title:'Hội thoại mới',updated:0,model:'',own:true}
const prompts=[
 {title:'Tìm hiểu dự án',text:'Đọc cấu trúc dự án hiện tại và giải thích các thành phần chính. Chưa thay đổi tệp.',icon:Layers3},
 {title:'Rà soát thay đổi',text:'Rà soát các thay đổi hiện tại, ưu tiên lỗi có thể tái hiện và rủi ro hồi quy. Chưa sửa tệp.',icon:GitBranch},
 {title:'Tìm lỗi',text:'Kiểm tra dự án và đề xuất cách xử lý lỗi quan trọng nhất bạn tìm thấy.',icon:FileSearch}
]
const plugins=[remarkGfm]
const MarkdownBlock=memo(function MarkdownBlock({text}:{text:string}){
 return <Markdown remarkPlugins={plugins} skipHtml components={{
   a:({children})=><span className="md-link">{children}</span>,
   img:({alt})=><span>{alt||'Hình ảnh'}</span>,
   pre:({children})=><div className="code-block"><button className="copy-code" title="Sao chép mã" aria-label="Sao chép mã" onClick={e=>copy(e.currentTarget.nextElementSibling?.textContent||'')}><Copy size={14}/></button><pre>{children}</pre></div>,
   table:({children})=><div className="table-scroll"><table>{children}</table></div>
 }}>{text}</Markdown>
})
const Message=memo(function Message({row,stream=false,openImage}:{row:Part;stream?:boolean;openImage?:(value:Part,index:number)=>void}){
 const user=row.role==='user'
 return <article data-part={row.id} className={'message '+(user?'mine':row.phase==='commentary'?'note':'bot')}>
  {!user&&<div className="message-person"><SquareTerminal/>Codex{row.phase==='plan'&&<span className="tag">Kế hoạch</span>}</div>}
  {row.text&&<div className="message-body">{user?<div className="user-text">{row.text}</div>:stream?<div className="stream-text">{row.text}<i/></div>:<MarkdownBlock text={row.text}/>}</div>}
  <MediaCards row={row} open={openImage}/>
  <div className="message-foot"><time>{row.time?((date(row.time)===date(Date.now())?'':date(row.time).slice(0,5)+' · ')+clock(row.time)):''}</time>{row.text&&<IconButton label="Sao chép tin nhắn" onClick={()=>copy(row.text)}><Copy/></IconButton>}</div>
 </article>
})
function merge(previous:Part[],next:Part[]){
 const byId=new Map(previous.map(p=>[p.id,p]))
 for(const p of next)byId.set(p.id,p)
 return Array.from(byId.values())
}
function ClockQueue({count,text,question}:{count:number;text:string;question:boolean}){
 const status=question?count+' tin chờ · Còn câu hỏi chưa trả lời':count>1?count+' tin đang chờ Codex PC':'Đang chờ Codex PC'
 return <><Clock3/><span><b>{status}</b><small>{text}</small></span></>
}
export function Chat({state,desktopChat,visible,project,choose,phone,detail,setDetail,online,manage,connection,openReply,settings,quota,result,consumeResult}:Props&{result?:import('./link').FinishedChat;consumeResult:()=>void}){
 const send=senderForPc(phone?.selected)
 const checks=useReceiptChecks(phone?.selected,phone?.connection||phone?.via,online,!!state.deliveryReceipts)
 const [list,setList]=useState<Thread[]>([]),[cursor,setCursor]=useState(''),[q,search]=useState(''),[loading,busy]=useState(false)
 const [archivedList,archiveList]=useState(false)
 const [current,setCurrent]=useState<Thread>(newThread),[parts,setParts]=useState<Part[]>([]),[older,setOlder]=useState(''),[hydrating,hydrate]=useState(false)
 const [text,edit]=useState(''),[dialog,modal]=useState(''),[error,warn]=useState(''),[waiting,setWaiting]=useState(false)
 const [atBottom,stick]=useState(true),[stream,streaming]=useState('')
 const [partial,cut]=useState(false)
 const [media,setMedia]=useState<MediaSelection>()
 const headMark=useRef(''),reading=useRef(0)
 const watch=useRef(''),lastPage=useRef<LastPage|undefined>(undefined)
 const [live,connectedFeed]=useState(false),[news,flagNews]=useState(false)
 const [missed,requestRefresh]=useState(0)
 const nextThread=useRef<{thread:Thread;target:string}|null>(null),morePages=useRef(false)
 const [font,fontSize]=useState(()=>Number(localStorage.getItem('reader-font')||'16'))
 const [finding,startFind]=useState(false),[needle,findText]=useState(''),[position,moveTo]=useState(0)
 const voiceId=useRef(''),findField=useRef<HTMLInputElement>(null)
 const searchKey=(s:string)=>s.toLocaleLowerCase('vi-VN').normalize('NFD').replace(/\p{M}/gu,'').replaceAll('đ','d')
 const matches=needle.trim()?parts.filter(p=>p.role!=='tool'&&searchKey(p.text).includes(searchKey(needle.trim()))):[]
 const matched=matches[position%Math.max(1,matches.length)]?.id
 useEffect(()=>{
   const node=scroller.current
   if(!node||!matched||!finding)return
   const item=Array.from(node.querySelectorAll<HTMLElement>('[data-part]')).find(el=>el.dataset.part===matched)
   if(!item)return
   item.classList.add('found-message');tail.current=false;stick(false)
   requestAnimationFrame(()=>item.scrollIntoView({block:'center',behavior:'smooth'}))
   return()=>item.classList.remove('found-message')
 },[matched,finding,needle])
 useEffect(()=>{if(finding)requestAnimationFrame(()=>findField.current?.focus())},[finding])
 function closeFind(){startFind(false);moveTo(0);findText('')}
 function startVoice(){voiceId.current=uid();send('voice',{rid:voiceId.current})}
 const [tools,showTools]=useState(()=>localStorage.getItem('reader-tools')!=='no')
 const [inspect,inspectItem]=useState<Part>()
 const [progress,reportProgress]=useState('')
 const openActivity=useCallback((item:Part)=>{inspectItem(item);modal('activity')},[])
 const [wasInterrupted,interrupt]=useState(false)
 const [lost,setLost]=useState('')
 const [unconfirmed,showUnconfirmed]=useState<Draft>()
 const pendingReceipt=useRef<Draft>(undefined)
 function hold(draft?:Draft){pendingReceipt.current=draft;showUnconfirmed(draft)}
 const [delivered,offerResult]=useState<{project:string;thread:Thread}>()
 useEffect(()=>{
   if(!delivered)return
   if(delivered.project===project&&delivered.thread.id===current.id){offerResult(undefined);return}
   if(!visible||!detail||waiting)return
   const timer=window.setTimeout(()=>offerResult(undefined),15000)
   return()=>clearTimeout(timer)
 },[delivered,project,current.id,visible,detail,waiting])
 const [checking,review]=useState(false)
 const [image,attach]=useState(''),[converting,processImage]=useState(false)
 const imageRID=useRef(''),picker=useRef<HTMLInputElement>(null),lostImage=useRef('')
 const attachments=useRef(new Map<string,string>())
 const listRID=useRef(''),readRID=useRef(''),activeId=useRef(''),queued=useRef<Draft|null>(null)
 const box=useRef<HTMLTextAreaElement>(null),scroller=useRef<HTMLDivElement>(null),tail=useRef(true),prevHeight=useRef(0)
 const reload=useRef(0),fetchProject=useRef(''),booted=useRef(false),typing=useRef(false)
 const folder=state.projects.find(s=>s.id===project),running=state.active.find(a=>a.thread===current.id)
 const work=state.active.filter(a=>a.project===project)
 const mode=useTurnOptions(state.models,phone?.selected||'windows')
 const {selected,effort,tier}=mode
 const can=state.status==='ready'&&online&&!!folder
 const draftKey=(projectId:string,threadId='')=>'draft:'+(phone?.selected||'windows')+':'+projectId+':'+threadId
 const pending=state.pending.filter(a=>a.thread===current.id)
 const hasQuestion=!!current.id&&pending.some(a=>a.type==='question')
 const id=current.id
 const book=useSchedules(online&&desktopChat,phone?.selected||'windows',visible)
 const scheduled=book.jobs.filter(j=>j.thread===id&&j.project===project)
 const desktopWorking=!!id&&!current.archived&&!!state.desktopActive?.includes(id)&&!running
 const liveTurn=!!running||desktopWorking
 const parallelKey='parallel:'+phone?.selected
 const [preferParallel,prefer]=useState(()=>localStorage.getItem(parallelKey)!=='off')
 const parents=useRef(new Map<string,{thread:Thread;project:string;inherited:boolean}>())
 const parent=parents.current.get(id)
 const canSplit=!!(mobile&&desktopChat&&state.parallelChats&&id&&!current.archived)
 const offerSplit=canSplit&&(liveTurn||!!pending.length)
 const split=offerSplit&&preferParallel
 const routeKey='desktop-route:'+(phone?.selected||'windows')
 const [background,setBackground]=useState(()=>localStorage.getItem(routeKey)==='background')
 useEffect(()=>{setBackground(localStorage.getItem(routeKey)==='background')},[routeKey])
 const routeChoice=!!(desktopChat&&state.desktopFirst&&!current.archived)
 const openingAfter=!!state.openingAfter?.includes(id)
 const transferTurn=useRef('')
 function transfer(){
   if(!running)return
   transferTurn.current=running.turn;modal('handoff')
 }
 function handoff(action:'after'|'interrupt'|'cancel'){
   if(!can||!running||running.turn!==transferTurn.current||!state.desktopHandoff)return
   const target={thread:id,project,expectedTurnId:running.turn}
   modal('')
   if(mobile){
     if(action==='interrupt')send('stop',target)
   }else send('openCodex',{...target,action,confirmed:action==='interrupt'})
 }
 function sendRoute(bg:boolean){
   setBackground(bg);localStorage.setItem(routeKey,bg?'background':'desktop');modal('')
 }
 useEffect(()=>{
   if((dialog==='handoff'&&(!can||!running||running.turn!==transferTurn.current))||(dialog==='sendRoute'&&!routeChoice))modal('')
 },[dialog,running?.turn,can,routeChoice,id,project])
 function routing(value:boolean){
   prefer(value);localStorage.setItem(parallelKey,value?'on':'off')
 }
 const steering=useRef(new Map<string,Draft>())
 const [steerCount,markSteer]=useState(0)
 const shared=desktopChat&&!!id&&!running
 const basicMode=!!running&&!!state.turnModes
 const syncMode=shared&&!!state.desktopModes||basicMode
 const [syncing,setSyncing]=useState(false),[modeProblem,setModeProblem]=useState('')
 const modeRequest=useRef(''),modeDeadline=useRef(0),requestedSheet=useRef('')
 useEffect(()=>{
   modeRequest.current='';setSyncing(false);setModeProblem('')
   return()=>clearTimeout(modeDeadline.current)
 },[project,id,syncMode,online,running?.turn])
 const modeTurn=useRef('')
 const openMode=(name:string)=>{modeTurn.current=running?.turn||'';setModeProblem('');modal(name)}
 useEffect(()=>{
   if(!['model','effort','speed'].includes(dialog))return
   if(modeTurn.current!==(running?.turn||'')||!online||!can){
     modal('');warn('Lượt hoặc kết nối đã thay đổi. Chọn lại cài đặt để áp dụng.')
   }
 },[running?.turn,online,can,dialog])
 function applyMode(value:string,speed:string,model?:string){
   if(!syncMode||!id||!selected||!can||modeRequest.current||current.archived||modeTurn.current!==(running?.turn||''))return
   const rid=uid()
   modeRequest.current=rid;requestedSheet.current=dialog;setSyncing(true);setModeProblem('')
   send(basicMode?'turnMode':'desktopMode',{rid,thread:id,project,model:model||selected.id,effort:value,serviceTier:speed,
     changeModel:!!model,expectedTurnId:running?.turn,
     changeEffort:dialog==='effort'&&value!==effort,changeSpeed:dialog==='speed'||dialog==='effort'&&speed!==tier})
   clearTimeout(modeDeadline.current)
   modeDeadline.current=window.setTimeout(()=>{
     if(modeRequest.current!==rid)return
     modeRequest.current='';setSyncing(false);setModeProblem('Chưa có xác nhận. Kiểm tra lại mức trên PC.');warn('Chưa có xác nhận. Kiểm tra lại mức trên PC.')
   },16000)
 }
 const busyIds=new Set([...state.active.map(t=>t.thread),...(state.desktopActive||[]),...state.pending.map(t=>t.thread)])
 const actions=useThreadActions(visible&&(!mobile||!detail),desktopChat&&can,busyIds,row=>pickThread(row,row.project),mobile?phone?.selected||'':'windows')
 const [queue,setQueue]=useState<QueueRow[]>([]),[receipt,receiptText]=useState('')
 const [reviewQueue,reviewHead]=useState<QueueRow>(),[checkingHead,setCheckingHead]=useState(false)
 const checkHead=useRef(''),checkTimeout=useRef(0)
 const sameHead=!!reviewQueue&&queue[0]?.client===reviewQueue.client&&queue[0]?.text===reviewQueue.text&&!!queue[0]?.canSteer
 useEffect(()=>{
   checkHead.current='';setCheckingHead(false);reviewHead(undefined)
   if(dialog==='steerQueued')modal('')
   return()=>window.clearTimeout(checkTimeout.current)
 },[id,project,online,desktopChat,phone?.selected])
 function steerQueued(){
   if(!sameHead||!reviewQueue||!can||!shared||checkHead.current)return
   const rid=checkHead.current=uid()
   setCheckingHead(true);warn('');modal('')
   send('steerQueued',{rid,project,thread:id,client:reviewQueue.client,confirmed:true})
   checkTimeout.current=window.setTimeout(()=>{
     if(checkHead.current!==rid)return
     checkHead.current='';setCheckingHead(false);warn('Chưa xác nhận được chuyển hướng. Kiểm tra hàng đợi trước khi thử lại.')
   },22000)
 }
 const acceptedAt=useRef(0)
 useEffect(()=>{setQueue([]);receiptText('');acceptedAt.current=0},[id,project])
 useEffect(()=>{if(!receipt)return;const job=window.setTimeout(()=>receiptText(''),4800);return()=>clearTimeout(job)},[receipt])
 useEffect(()=>{if(!online||!desktopChat){setQueue([]);if(dialog==='schedule'||dialog==='agenda')modal('')}},[online,desktopChat,dialog])
 const openPhoto=useCallback((row:Part,index:number)=>{
   if(!activeId.current||!project)return
   const entry=row.media?.[index]||{key:'',name:'Ảnh trong hội thoại',kind:'image' as const,mime:'',size:0}
   setMedia({entry,project,thread:activeId.current,item:row.id,index,cursor:row.source||''});modal('photo')
 },[project])
 function updateList(more=false){
  if(!can||state.library)return
  listRID.current=uid();busy(true)
  send('list',{project,search:q,cursor:more?cursor:'',rid:listRID.current,archived:archivedList})
 }
 function releaseFeed(reset=false){
   if(watch.current&&online)send('unwatch',{watch:watch.current})
   watch.current='';connectedFeed(false)
   if(reset){requestRefresh(0);lastPage.current=undefined;flagNews(false);headMark.current=''}
 }
 function load(thread:string,more=false,quiet=false){
  if(!can||!thread)return
  if(quiet&&Date.now()-reading.current<15000)return
  reading.current=Date.now();readRID.current=uid();if(!quiet)hydrate(true)
  if(!more&&!quiet)morePages.current=false
  const known=quiet?headMark.current:''
  const previous=lastPage.current
  const baseline=known&&previous?.thread===thread&&previous.project===project?previous.rid:''
  send('read',{thread,project,desktopQueue:desktopChat&&!more,rid:readRID.current,known,cursor:more?older:'',
   watch:!more&&document.visibilityState==='visible',baseline})
 }
 function rememberImage(){
  const key=project+':'+id
  if(image)attachments.current.set(key,image);else attachments.current.delete(key)
  if(attachments.current.size>5)attachments.current.delete(attachments.current.keys().next().value!)
 }
 function selectImage(){
  if(mobile){imageRID.current=uid();processImage(true);send('selectImage',{rid:imageRID.current})}
  else picker.current?.click()
 }
 async function chooseImage(file?:File){
  if(!file)return
  const rid=imageRID.current=uid()
  processImage(true);warn('')
  try{const data=await resizePhoto(file);if(imageRID.current===rid)attach(data)}
  catch(e){if(imageRID.current===rid)warn(e instanceof Error?e.message:'Không đọc được ảnh.')}
  finally{if(imageRID.current===rid)processImage(false)}
 }
 function saveComposer(target:string,next=''){
  if(rememberDraft(draftKey(project,id),text,draftKey(target,next)))return true
  warn('Đang giữ 32 bản nháp. Hãy gửi hoặc xóa bớt một bản trước khi tiếp tục.')
  return false
 }
 useEffect(()=>{
  if(!mobile||!online)return
  const save=(event:Event)=>{
   if(!project)return
   if(!saveComposer('', '')){
     event.preventDefault()
     window.dispatchEvent(new CustomEvent('umi-draft-full'))
   }
  }
  window.addEventListener('umi-before-switch',save)
  return()=>window.removeEventListener('umi-before-switch',save)
 },[online,project,id,text,phone?.selected])
 function change(t:Thread,open=true,switched=false){
  if(waiting||(!switched&&!saveComposer(project,t.id)))return
  closeFind();voiceId.current='';reportProgress('');inspectItem(undefined)
  if(!switched)rememberImage()
  imageRID.current='';processImage(false);attach(attachments.current.get(project+':'+t.id)||'')
  edit(loadDraft(draftKey(project,t.id)))
  releaseFeed(true);activeId.current=t.id;setCurrent(t);setParts([]);setOlder('');cut(false);hydrate(false);warn('');interrupt(false);streaming('');setLost('')
  setDetail(open);tail.current=true;stick(true);readRID.current='';headMark.current='';reading.current=0
  mode.open(t)
  if(t.id)load(t.id)
  else if(!mobile)requestAnimationFrame(()=>box.current?.focus())
 }
 function pickThread(t:Thread,target:string){
  if(waiting)return
  modal('')
  if(target===project){change(t);return}
  if(!saveComposer(target,t.id))return
  rememberImage();nextThread.current={thread:t,target}
  choose(target)
 }
 function createIn(target?:string){
   if(target)pickThread(newThread,target)
   else if(mobile&&project){if(!id&&(text.trim()||image)){modal('reset');return}change(newThread)}
   else modal('create')
 }
 function switchProject(to:string){
  modal('')
  if(to===project)return
  if(!saveComposer(to))return
  rememberImage();choose(to);setDetail(false)
 }
 function unresolved(draft:Draft){
   if(queued.current===draft){queued.current=null;setWaiting(false);review(false)}
   if(steering.current.delete(draft.rid))markSteer(steering.current.size)
   hold(draft.opened?{...draft,prev:draft.opened}:draft)
 }
 function received(client:string,thread:string){
   const held=pendingReceipt.current
   if(!client||queued.current?.rid!==client&&!steering.current.has(client)&&held?.rid!==client)return
   const matches=(draft?:Draft|null)=>draft?.rid===client&&draft.project===project&&
     (draft.prev===thread||activeId.current===thread&&queued.current===draft)
   if(matches(queued.current)){queued.current=null;setWaiting(false);review(false);checks.finish(client)}
   if(matches(steering.current.get(client))){steering.current.delete(client);markSteer(steering.current.size);checks.finish(client)}
   if(matches(held)){checks.finish(client);hold(undefined)}
 }
 function sendText(){
   if(!can||!text.trim()||queued.current||hydrating||typing.current||converting||current.archived)return
   if(id&&!current.own&&!desktopChat){warn('Trên PC, vào Thiết bị và bật Toàn quyền Codex cho điện thoại này.');return}
   const parallel=canSplit&&preferParallel
   const op=liveTurn&&!split?'steer':'send'
   const references=menu.selected()
   if(references.length&&!desktopChat){warn('Quyền Codex trên PC đã thay đổi. Hãy kiểm tra lại các mục đã chọn.');return}
   const draft:Draft={rid:uid(),text:text.trim(),prev:id,project,time:Date.now(),image:image||undefined,origin:parallel?current:undefined,references}
   menu.close();menu.clear()
   queued.current=draft;setWaiting(true);warn('');interrupt(false);setLost('');modal('');review(false)
   checks.begin({operation:op,client:draft.rid,thread:id,project})
   attach('');attachments.current.delete(project+':'+id);edit('');removeDraft(draftKey(project,id));stick(true);tail.current=true
   send(op,{rid:draft.rid,followUp:!split,queueIfBusy:!parallel&&desktopChat&&!running&&!!id,thread:id,project,text:draft.text,image:draft.image,model:selected?.id,effort,serviceTier:tier,
      ...(references.length?{references:references.map(({key,kind})=>({key,kind}))}:{}),
      desktop:desktopChat&&(!running||split),...(routeChoice&&background?{background:true}:{}),...(parallel?{parallel:split,parallelIfBusy:true}:{})})
   window.setTimeout(()=>{if(queued.current?.rid===draft.rid){
     unresolved(draft)
   }},54000)
 }
 function bottom(){const node=scroller.current;if(node)node.scrollTop=node.scrollHeight;tail.current=true;stick(true)}
 function loadSoon(){
   window.clearTimeout(reload.current)
   reload.current=window.setTimeout(()=>{if(fetchProject.current===project)updateList()},360)
 }
 useEffect(()=>{
  if(!online||state.status!=='ready'||folder||state.library&&state.libraryReady===false)return
  // An empty, fully loaded catalog means access was withdrawn, not a transient reconnect.
  releaseFeed(true);activeId.current='';fetchProject.current='';nextThread.current=null;readRID.current='';setMedia(undefined)
  imageRID.current='';voiceId.current='';lostImage.current=''
  checks.clear();parents.current.clear();hold(undefined);offerResult(undefined);review(false);steering.current.clear();markSteer(0)
  attachments.current.clear();queued.current=null;setWaiting(false);setLost('');attach('');edit('')
  setCurrent(newThread);setList([]);setParts([]);setOlder('');warn('');hydrate(false);modal('');inspectItem(undefined)
  closeFind();reportProgress('');streaming('');interrupt(false)
 },[online,state.status,!!folder,state.library,state.libraryReady])
 useEffect(()=>{
  if(!can||!visible)return
  if(nextThread.current&&nextThread.current.target===project){
   const entry=nextThread.current;nextThread.current=null;fetchProject.current=project
   if(!state.library){search('');setCursor('');setList([])}
   change(entry.thread,true,true);return
  }
  if(fetchProject.current!==project){
   imageRID.current='';processImage(false);attach(attachments.current.get(project+':')||'')
   releaseFeed(true);fetchProject.current=project;search('');setList([]);setCursor('');setCurrent(newThread);activeId.current=''
   setParts([]);setOlder('');warn('');edit(loadDraft(draftKey(project)));hydrate(false);cut(false);streaming('');interrupt(false);setLost('');reportProgress('');mode.open(newThread);inspectItem(undefined);modal('')
  }else if(id&&!morePages.current)load(id,false,true)
  booted.current=true
 },[can,visible,project])
 useEffect(()=>{
  if(!result||result.host!==phone?.selected||!visible||!can||waiting||dialog)return
  if(!state.projects.some(f=>f.id===result.project)){
    if(state.library&&state.libraryReady===false)return
    consumeResult();warn('PC không còn chia sẻ dự án của hội thoại này.');return
  }
  consumeResult()
  if(result.thread===id&&result.project===project){
    setDetail(true);tail.current=true;headMark.current='';reading.current=0;load(id,false,true);return
  }
  const row=list.find(x=>x.id===result.thread)
  pickThread(row||{...newThread,id:result.thread,own:false,title:'Kết quả Codex'},result.project)
 },[result,visible,can,waiting,dialog,state.projects,state.libraryReady,phone?.selected])
 useEffect(()=>{
   if(!can||!visible||state.library)return
   const timer=window.setTimeout(()=>updateList(),q?240:0)
   return()=>window.clearTimeout(timer)
 },[can,visible,project,q,archivedList,state.library,state.revision])
 const watching=can&&visible&&!!id&&(desktopChat||!current.own)&&!current.archived&&(!mobile||detail)
 useEffect(()=>{
   if(!watching){releaseFeed();return}
   const visibility=()=>{
     if(document.visibilityState!=='visible'){releaseFeed();return}
     requestRefresh(n=>n+1)
   }
   document.addEventListener('visibilitychange',visibility)
   return()=>document.removeEventListener('visibilitychange',visibility)
 },[watching,id,live])
 useEffect(()=>{
   if(!watching||hydrating||waiting||news)return
   const refresh=()=>{
     if(document.visibilityState==='visible'&&(tail.current||live))load(id,false,true)
   }
   // Old hosts continue to work. On a live host the timer is just a lease
   // renewal and recovery path for a missed packet or a sleeping PC.
   const timer=window.setInterval(refresh,queue.length?850:live?12000:1450)
   return()=>window.clearInterval(timer)
 },[watching,id,hydrating,waiting,queue.length,live,news])
 useEffect(()=>{
   if(!watching||!missed||hydrating||waiting||document.visibilityState!=='visible')return
   requestRefresh(0)
   if(!tail.current){flagNews(true);return}
   load(id,false,true)
 },[missed,watching,id,waiting,hydrating])
 useEffect(()=>{
   if(news&&atBottom&&watching&&!hydrating&&!waiting){flagNews(false);load(id,false,true)}
 },[news,atBottom,watching,hydrating,waiting,id])
 useEffect(()=>{
   if(!online){
    if(queued.current)review(true)
    hydrate(false);busy(false);reading.current=0;readRID.current='';listRID.current=''
   }
 },[online])
 useLayoutEffect(()=>{
   const node=box.current;if(!node)return
   node.style.height='0px';node.style.height=Math.min(150,Math.max(28,node.scrollHeight))+'px'
 },[text,detail,visible])
 useLayoutEffect(()=>{
  if(!visible||!scroller.current)return
  if(prevHeight.current>0){scroller.current.scrollTop+=scroller.current.scrollHeight-prevHeight.current;prevHeight.current=0}
  else if(tail.current)bottom()
 },[parts,waiting,detail,visible,!!running,pending.length])
 useEffect(()=>{
  const resize=()=>{if(tail.current)requestAnimationFrame(bottom)}
  window.addEventListener('resize',resize)
  return()=>window.removeEventListener('resize',resize)
 },[])
 useEffect(()=>{
  if(!visible)return
  const key=(e:KeyboardEvent)=>{
   if(e.defaultPrevented)return
   if(e.ctrlKey&&e.key.toLowerCase()==='n'&&!document.querySelector('.scrim')){e.preventDefault();change(newThread)}
   if(e.key==='Escape'&&!document.querySelector('.scrim')&&mobile){if(finding)closeFind();else setDetail(!detail)}
  }
  document.addEventListener('keydown',key)
  return()=>document.removeEventListener('keydown',key)
 })
 usePackets(p=>{
  if(checkHead.current&&p.rid===checkHead.current&&(p.kind==='queuedSteerResult'||p.kind==='error')){
    if(p.kind!=='error'&&(p.client!==reviewQueue?.client||p.thread!==id||p.project!==project))return
    checkHead.current='';clearTimeout(checkTimeout.current);setCheckingHead(false);reviewHead(undefined)
    if(p.kind==='error')warn(p.message||'Chưa thể chuyển hướng. Hãy kiểm tra tin đang chờ.')
    else if(p.result==='steered')receiptText('Đã bổ sung vào lượt đang chạy')
    else if(p.result==='accepted')receiptText('Codex đã nhận tin ở lượt mới')
    else if(p.result==='queued')warn('Tin vẫn chờ. Codex cần hiện đúng chat và nút Chuyển hướng trên PC. Không cần gửi lại.')
    else warn('Chưa xác nhận được chuyển hướng. Hãy kiểm tra chat trước khi gửi thêm.')
    headMark.current='';reading.current=0;load(id,false,true)
    return
  }
  if(p.kind==='modeChanged'&&p.thread===activeId.current&&p.project===project&&syncMode&&state.models.some(m=>m.id===p.model)){
    mode.synced({model:p.model,effort:p.effort,tier:p.serviceTier});return
  }
  if(modeRequest.current&&p.rid===modeRequest.current&&(p.kind==='desktopModeResult'||p.kind==='error')){
    modeRequest.current='';clearTimeout(modeDeadline.current);setSyncing(false)
    if(p.thread!==activeId.current||p.project!==project||!syncMode)return
    if(p.kind==='error'){
       if(dialog==='effort'||dialog==='speed'||dialog==='model')setModeProblem(p.message)
       else warn(p.message)
    }else{
       mode.synced({model:p.model,effort:p.effort,tier:p.serviceTier})
       if(dialog===requestedSheet.current&&(dialog==='speed'||dialog==='model'))modal('')
       setModeProblem('');receiptText((p.applied?'Áp dụng từ bước tiếp theo':'Đã đồng bộ với Codex PC')+' · '+modelName(p.model)+' · '+(efforts[p.effort]||p.effort)+(p.serviceTier==='priority'?' · Fast':p.serviceTier==='ultrafast'?' · Ultrafast':''))
    }
    return
  }
  if(p.kind==='deliveryState'){
    const draft=queued.current?.rid===p.rid?queued.current:steering.current.get(p.rid)
    if(!draft)return
    if(queued.current===draft)review(true)
    if(p.state==='unknown'){
      if(draft.project===project&&activeId.current&&activeId.current===(draft.opened||draft.prev)){headMark.current='';reading.current=0;load(activeId.current,false,true)}
      if(!state.deliveryReceipts||Date.now()-draft.time>=3800)unresolved(draft)
    }
    return
  }
  if((p.kind==='accepted'||p.kind==='steerResult')&&p.rid&&p.thread){
    // A long outage can outlast the composer deadline. A late receipt has
    // the same scope as a live one, but must not replace newer work.
    const late=pendingReceipt.current?.rid===p.rid?pendingReceipt.current:undefined
    const draft=queued.current?.rid===p.rid?queued.current:late
    if(draft){
      if(draft.project!==p.project||!late&&p.project!==project)return
      const branch=p.kind==='accepted'&&p.parallel&&draft.origin&&!!draft.prev&&p.thread!==draft.prev
      if(draft.prev&&p.thread!==draft.prev&&!branch)return
      if(branch&&draft.origin){
        if(parents.current.size>=32)parents.current.delete(parents.current.keys().next().value!)
        parents.current.set(p.thread,{thread:draft.origin,project:draft.project,inherited:!!p.inherited})
      }
      const here=draft.project===project&&activeId.current===p.thread
      if(p.kind==='accepted'&&!here&&(!draft.prev||branch||late)){
        const target={...newThread,id:p.thread,own:!p.desktop,title:draft.text.slice(0,84),updated:Date.now()}
        const moved=draft.project!==project||activeId.current!==draft.prev||!visible||mobile&&!detail
        if(late&&(moved||queued.current||text||image||converting||typing.current||dialog||finding||voiceId.current)){
          offerResult({thread:target,project:draft.project})
        }else{
          if(branch){reportProgress('');streaming('');closeFind();setQueue([])}
          activeId.current=p.thread;setCurrent(target)
          releaseFeed(true);setParts([]);setOlder('');morePages.current=false;reading.current=0
          load(p.thread,false,true)
        }
      }
      if(late){
        if(!p.steering){
          hold(undefined)
          if(here&&p.kind==='accepted'){
            receiptText('PC đã xác nhận tin nhắn');headMark.current='';reading.current=0;load(p.thread,false,true)
          }
        }
      }else{
        review(false)
        if(p.kind==='steerResult'){queued.current=null;setWaiting(false)}
      }
      if(p.kind==='steerResult')steering.current.set(p.rid,draft)
    }
    if(!p.steering)checks.finish(p.rid)
  }
  if(p.kind==='steerResult'&&steering.current.has(p.rid)){
    const draft=steering.current.get(p.rid)!
    steering.current.delete(p.rid);markSteer(steering.current.size)
    if(p.project===project&&p.thread===activeId.current){
      if(p.result==='steered')receiptText('Đã bổ sung vào lượt đang chạy')
      else if(p.result==='queued'){
        acceptedAt.current=Date.now()
        setQueue(old=>old.some(x=>x.client===draft.rid)?old:[...old,{client:draft.rid,text:draft.text}])
        receiptText(hasQuestion?'Tin nhắn không thay cho câu trả lời.':'Tin đang chờ trong đúng hội thoại trên PC')
      }
      else if(p.result==='accepted')receiptText('Lượt trước vừa kết thúc · Codex đã nhận tin')
      else if(p.result==='withdrawn'||p.result==='notSent'){
        lostImage.current=draft.image||'';setLost(draft.text);warn(p.result==='notSent'?'Chưa gửi. Kiểm tra lượt chạy, tên chat và tin đang chờ trên Codex PC.':'Chưa thể bổ sung vào lượt đang chạy. Đã rút tin khỏi hàng đợi.')
      }else unresolved(draft)
      headMark.current='';reading.current=0;load(p.thread,false,true)
    }else if(p.result==='withdrawn'||p.result==='notSent'){rememberDraft(draftKey(draft.project,draft.prev),draft.text,'');receiptText('Chưa gửi được tin bổ sung ở hội thoại trước')}
    return
  }
  if(p.kind==='threadListChanged'&&!state.library&&visible){clearTimeout(reload.current);reload.current=window.setTimeout(()=>updateList(),180);return}
  if(p.kind==='threadChanged'){
    setList(old=>old.filter(t=>t.id!==p.thread))
    if(p.action==='delete'){
      removeDraft(draftKey(p.project,p.thread));attachments.current.delete(p.project+':'+p.thread)
    }
    if(p.thread===activeId.current&&p.project===project){
      releaseFeed(true);readRID.current='';reading.current=0;hydrate(false);setQueue([])
      if(p.action==='delete'){
        activeId.current='';setCurrent(newThread);setParts([]);setOlder('');modal('');setMedia(undefined)
        reportProgress('');streaming('');interrupt(false);closeFind();mode.open(newThread)
        if(!text.trim()&&!image){edit(loadDraft(draftKey(project)));attach(attachments.current.get(project+':')||'')}
        else warn('Hội thoại đã xóa. Nội dung chưa gửi được giữ trong ô soạn tin.')
      }else setCurrent(old=>({...old,archived:p.action==='archive'}))
    }
    if(!p.batch&&!state.library&&p.project===project){clearTimeout(reload.current);reload.current=window.setTimeout(()=>updateList(),380)}
    return
  }
  if(p.kind==='historyChanged'){
    if(p.watch&&p.watch===watch.current&&watching)requestRefresh(n=>n+1)
    return
  }
  if(p.rid&&p.rid===readRID.current){
    reading.current=0
    if(p.thread===activeId.current&&p.project===project&&!p.append&&(p.kind==='history'||p.kind==='unchanged')){
      const foreground=p.live&&document.visibilityState==='visible'&&visible
      watch.current=foreground?p.rid:''
      connectedFeed(!!foreground)
      if(p.live&&!foreground)send('unwatch',{watch:p.rid})
    }
    if(p.thread===activeId.current&&p.project===project&&p.queue&&desktopChat){
      for(const row of p.queue)if(row.client)received(row.client,p.thread)
      setQueue(old=>!old.length&&!p.queue.length?old:p.queue)
      if(!p.queue.length&&acceptedAt.current&&Date.now()-acceptedAt.current<2400)headMark.current=''
    }
    if(p.kind==='unchanged')return
  }
  if(p.kind==='dictated'&&p.rid&&p.rid===voiceId.current){
    if(p.error)warn(p.error)
    else if(p.text)edit(old=>[old.trimEnd(),p.text.trim()].filter(Boolean).join(' ').slice(0,24000))
    voiceId.current='';return
  }
  if(p.kind==='photo'&&p.rid===imageRID.current){processImage(false);if(p.error)warn(p.error);if(p.data)attach(p.data);return}
  if(p.kind==='error'){
    if(p.rid&&p.rid===listRID.current){busy(false);warn(p.message)}
    if(p.rid&&p.rid===readRID.current){hydrate(false);warn(p.message)}
    if(queued.current&&p.rid===queued.current.rid){checks.finish(p.rid);review(false);edit(queued.current.text);menu.restore(queued.current.references||[]);attach(queued.current.image||'');setWaiting(false);queued.current=null;warn(p.message)}
    return
  }
  if(p.project!==project)return
  if(p.kind==='threads'&&p.rid===listRID.current){
    setList(old=>p.append?[...old,...p.rows.filter((t:Thread)=>!old.some(a=>a.id===t.id))]:p.rows);setCursor(p.cursor);busy(false)
    const selectedRow=p.rows.find((t:Thread)=>t.id===activeId.current)
    if(selectedRow)setCurrent(selectedRow)
  }
  if(p.kind==='opening'&&queued.current&&p.rid===queued.current.rid){
    if(queued.current.prev&&queued.current.prev!==p.thread)return
    queued.current.opened=p.thread;activeId.current=p.thread
    setCurrent(old=>({...old,id:p.thread,own:!p.desktop,title:p.fresh?p.title:old.title,updated:Date.now()}))
    if(p.fresh){releaseFeed(true);setParts([]);setOlder('');headMark.current='';morePages.current=false;reading.current=0}
  }
  if(p.kind==='accepted'&&p.rid===queued.current?.rid){
    const draft=queued.current
    setWaiting(false);queued.current=null
    if(!p.steering)checks.finish(p.rid)
    if(draft&&p.steering){
      steering.current.set(draft.rid,draft);markSteer(steering.current.size)
      window.setTimeout(()=>{
        if(steering.current.has(draft.rid))unresolved(draft)
      },70000)
    }else if(draft&&p.queued){
      acceptedAt.current=Date.now()
      setQueue(old=>old.some(x=>x.client===draft.rid)?old:[...old,{client:draft.rid,text:draft.text}])
      headMark.current='';reading.current=0
      load(p.thread,false,true)
    }else if(draft&&draft.text)setParts(old=>old.some(x=>x.role==='user'&&(x.client===draft.rid||x.text===draft.text&&x.time>=draft.time-1000))?old:
      [...old,{id:'local:'+draft.rid,role:'user',text:draft.text,time:draft.time,client:draft.rid}])
    loadSoon()
  }
  if(p.kind==='changed'||p.kind==='done'){if(visible)loadSoon()}
  if(!p.thread||p.thread!==activeId.current)return
  if(p.kind==='history'&&p.rid===readRID.current){
    if(!p.append&&p.live&&!tail.current&&!hydrating&&headMark.current&&p.mark!==headMark.current){
      flagNews(true);return
    }
    const rows=assemblePage(p,lastPage.current)
    if(!rows){
     if(p.reuse&&lastPage.current){releaseFeed(true);load(p.thread,false,true)}
     else{hydrate(false);warn('Chưa đồng bộ được tin mới. Hãy tải lại hội thoại.')}
     return
    }
    for(const row of rows)if(row.role==='user'&&row.client)received(row.client,p.thread)
    if(!p.append){
     headMark.current=p.mark||'';mode.applied(p);flagNews(false)
     lastPage.current=p.live?{thread:p.thread,project:p.project,rid:p.rid,rows}:undefined
    }
    if(p.append){morePages.current=true;prevHeight.current=scroller.current?.scrollHeight||0}
    setParts(old=>p.append?merge(rows,old):running?merge(rows,old):morePages.current?merge(old,rows):rows)
    setCurrent(old=>({...old,own:p.own}));if(p.append||!morePages.current)setOlder(p.cursor);cut(p.cut);hydrate(false)
  }
  if(p.kind==='progress'){reportProgress(p.message||'');return}
  if(p.kind==='part'){
    const row:Part=p.part
    if(row.role==='user'&&row.client)received(row.client,p.thread)
    if(row.role==='assistant')streaming(old=>old===row.id?'':old)
    setParts(old=>{
      const clean=row.role==='user'?old.filter(x=>!(x.id.startsWith('local:')&&(x.client&&x.client===row.client||x.text===row.text))):old
      return merge(clean,[row])
    })
  }else if(p.kind==='delta'){
    streaming(p.item)
    setParts(old=>{
     const found=old.find(x=>x.id===p.item)
     if(found)return old.map(x=>x===found?{...x,text:x.text+p.text}:x)
     return [...old,{id:p.item,text:p.text,role:'assistant',time:Date.now()}]
    })
  }else if(p.kind==='done'){
    streaming('');reportProgress('');interrupt(p.status==='interrupted');if(p.error)warn(p.error)
    setParts(old=>old.map(row=>row.role==='tool'&&row.state==='inProgress'?{...row,state:p.status==='completed'?'completed':'interrupted'}:row))
  }
 })
 const close=()=>{setMedia(undefined);inspectItem(undefined);modal('')}
 const menu=useComposerMenu({box,text,edit,scope:draftKey(project,id),project,pc:phone?.selected,warn,
   enabled:visible&&(!mobile||detail)&&can&&!current.archived&&!waiting&&!dialog,
   supported:!!state.composerHints,allowed:desktopChat,
   allowedCommand:name=>{
    if(name==='schedule')return !!id&&desktopChat
    if(name==='agenda')return desktopChat
    if(name==='find')return !!id&&mobile
    if(['model','effort','fast'].includes(name))return !!selected&&(!running||basicMode)&&(!shared||syncMode)&&
      !syncing&&!hydrating&&(name!=='fast'||!!mode.available.length)&&(name!=='effort'||!!effort)
    return true
   },
   execute:name=>{
    if(name==='new'||name==='project'){modal('create');return}
    if(name==='image'){mobile?selectImage():picker.current?.click();return}
    if(name==='find'){startFind(true);return}
    if(name==='schedule'||name==='agenda'){modal(name);return}
    openMode(name==='fast'?'speed':name)
   }})
 useEffect(()=>{if(media&&(!visible||media.thread!==id||media.project!==project||dialog!=='photo')){setMedia(undefined);if(dialog==='photo')modal('')}},[media,visible,id,project,dialog])
 const hasApprovals=state.pending.length>0
 const lead=work.find(x=>x.thread!==id)
 const orderedList=archivedList||state.library?list:[...list].sort(actions.pins.compare)
 const listPane=<div className="thread-pane">
   <div className="thread-heading"><h1>Hội thoại</h1>
    {phone&&<button className="network-badge" onClick={connection}>{phone.via==='usb'?<Usb/>:<Wifi/>}{transport(phone.via)}{phone.stats?.rtt!=null?' · '+ms(phone.stats.rtt)+' ms':''}</button>}
    {!mobile&&<IconButton label="Hội thoại mới" className="new-chat" onClick={()=>change(newThread)}><SquarePen/></IconButton>}
   </div>
   <button className="project-choice" onClick={()=>modal('projects')}><FolderClosed/><span>{folder?.name||'Chọn dự án'}</span><ChevronDown/></button>
   <div className="search-row"><Search/><input type="search" placeholder="Tìm hội thoại" value={q} onChange={e=>search(e.target.value)}/><IconButton label="Làm mới hội thoại" onClick={()=>updateList()}><RefreshCw className={loading?'spin':''}/></IconButton></div>
   {actions.toolbar(list.map(t=>({...t,project})))}
   {!actions.multi&&<div className="library-tabs">{[false,true].map(a=><button key={String(a)} aria-pressed={archivedList===a} onClick={()=>{if(archivedList!==a){setList([]);search('');setCursor('');archiveList(a)}}}>{a?'Lưu trữ':'Gần đây'}</button>)}</div>}
   {mobile&&<Button className="primary new-phone" onClick={()=>change(newThread)} disabled={!can}><Plus/>Hội thoại mới</Button>}
   <div className="thread-list scroll">
   {!folder?<div className="list-empty">Thêm thư mục ở mục Dự án trên PC.</div>:state.status==='error'?<ErrorBox text={state.error}/>:loading&&!list.length?<Loader text="Đang tải…"/>:
    !list.length?<div className="list-empty"><MessageSquare/><b>{q?'Không tìm thấy kết quả':'Chưa có hội thoại'}</b><p>{q?'Thử từ khóa khác.':'Bắt đầu bằng một yêu cầu cho Codex.'}</p></div>:
    orderedList.map((t,i)=>{
     const when=date(t.updated),today=date(Date.now()),yesterday=date(Date.now()-86400000),active=busyIds.has(t.id),approval=state.pending.some(a=>a.thread===t.id)
     const pinned=!archivedList&&actions.pins.has(t.id)
     const heading=pinned?!i:!i||!archivedList&&actions.pins.has(orderedList[i-1].id)||date(orderedList[i-1].updated)!==when
     return <div key={t.id}>{heading&&<div className="thread-date">{pinned?'Đã ghim':when===today?'Hôm nay':when===yesterday?'Hôm qua':when}</div>}
      <button className={'thread-item '+(id===t.id?'is-current':'')} {...actions.bind({...t,project})}>
       <div className="thread-title">{actions.mark(t.id)||(active?<LoaderCircle className="spin"/>:pinned?<Pin className="pinned-local"/>:t.own?<MessageSquare/>:<MonitorIcon/>)}<span>{t.title}</span></div>
       <div className="thread-meta"><span>{approval?'Chờ phản hồi':active?'Đang chạy':t.own?'Umi Link':'Từ Codex'}</span><small>{ago(t.updated)}</small></div>
      </button></div>
    })}
    {cursor&&<Button className="ghost full small" disabled={loading} onClick={()=>updateList(true)}>Xem thêm</Button>}
   </div>
  </div>
 const talk=<div className="talk">
  {mobile?<><MobileBar shared={shared&&!syncMode} title={id?current.title:''} model={selected?modelName(selected.id):''} drawerOpen={()=>{(document.activeElement as HTMLElement)?.blur();setDetail(false)}} pickModel={()=>openMode(shared&&!syncMode?'reader':'model')} newChat={()=>createIn()} actions={()=>modal('reader')} hasWork={hasApprovals} canPick={!!selected&&(!running||basicMode)&&!waiting&&!syncing&&!current.archived}/>
   {finding?<div className="phone-find"><Search/><input ref={findField} value={needle} onChange={e=>{findText(e.target.value);moveTo(0)}} onKeyDown={e=>{if(e.key==='Enter')moveTo(v=>(v+1)%Math.max(matches.length,1))}} placeholder="Tìm trong tin đã tải" aria-label="Tìm trong hội thoại"/>
    {needle&&<small>{matches.length?position%matches.length+1:0}/{matches.length}</small>}
    <IconButton label="Kết quả trước" disabled={!matches.length} onClick={()=>moveTo(p=>(p-1+matches.length)%matches.length)}><ChevronUp/></IconButton>
    <IconButton label="Kết quả sau" disabled={!matches.length} onClick={()=>moveTo(p=>(p+1)%matches.length)}><ChevronDown/></IconButton>
    <IconButton className="close-find" label="Đóng tìm kiếm" onClick={closeFind}><X/></IconButton>
   </div>:quota}
  </>:<div className="talk-bar">
   {mobile&&<IconButton label="Quay lại" onClick={()=>setDetail(false)}><ArrowLeft/></IconButton>}
   <div className="grow"><strong>{current.title}</strong>{mobile&&<span>{folder?.name} · {folder?.write?'Được sửa':'Chỉ đọc'}</span>}</div>
   {!mobile&&desktopChat&&<IconButton className="agenda-key" label="Tin nhắn đã hẹn" onClick={()=>modal('agenda')}><AlarmClock/>{book.jobs.length>0&&<i>{book.jobs.length}</i>}</IconButton>}
   {!mobile&&folder&&!desktopChat&&<ProjectMode project={folder}/>}
   {!mobile&&id&&<IconButton label="Mở trong Codex Desktop" onClick={()=>running&&state.desktopHandoff?transfer():send('openCodex',{thread:id})}><ArrowUpRight/></IconButton>}
   {id&&<IconButton label="Tải lại hội thoại" disabled={!!running||hydrating} onClick={()=>{tail.current=true;load(id)}}><RefreshCw className={hydrating?'spin':''}/></IconButton>}
   {mobile&&<IconButton label="Tùy chọn hội thoại" onClick={()=>modal('reader')}><MoreHorizontal/></IconButton>}
  </div>}
  {lead&&!running&&!hasApprovals&&<button className="running-strip" onClick={()=>change(list.find(t=>t.id===lead.thread)||{...newThread,id:lead.thread,title:'Đang xử lý'})}><LoaderCircle className="spin"/>Codex đang chạy ở hội thoại khác<ChevronRight/></button>}
  {id&&current.archived&&<div className="external-bar"><History/><span>Đã lưu trữ trên PC</span></div>}
  <div className="messages scroll" style={mobile?{'--reader':font+'px'} as React.CSSProperties:undefined} ref={scroller} onScroll={e=>{const node=e.currentTarget;tail.current=node.scrollHeight-node.scrollTop-node.clientHeight<82;stick(tail.current)}}>
   {!id&&!waiting&&!parts.length?<div className="welcome">
     <div className="welcome-icon"><SquareTerminal/></div><h2>{folder?mobile?'Bạn muốn làm gì?':'Bạn muốn Codex làm gì?':state.status==='starting'?'Đang mở Codex…':state.libraryReady===false&&state.library?'Đang tải dự án…':'Chưa có dự án'}</h2>
     {mobile&&folder?<FolderChip project={folder} choose={()=>modal('create')}/>:<p>{folder?'Đang làm việc trong '+folder.name:mobile?'Bật đồng bộ thanh bên hoặc chia sẻ thư mục từ Umi Link trên PC.':'Chọn một thư mục để bắt đầu.'}</p>}
     {folder?<div className="quick-prompts">{prompts.map(({title,text,icon:Icon})=><button type="button" key={title} onClick={()=>{edit(text);box.current?.focus()}}><Icon/>{title}<ArrowUpRight/></button>)}</div>:
      !mobile&&<Button className="primary" onClick={manage}>Quản lý dự án<ArrowUpRight/></Button>}
    </div>:<div className="message-width">
      {older&&<Button className="older ghost" disabled={hydrating} onClick={()=>load(id,true)}><History/>Tải tin nhắn cũ hơn</Button>}
      {partial&&(!mobile||tools)&&<div className="fine align-center">Một số hoạt động dài đã được thu gọn để tải nhanh.</div>}
      {hydrating&&!parts.length&&<Loader text="Đang mở hội thoại…"/>}
      {!hydrating&&id&&!parts.length&&!waiting&&!running&&!error&&<div className="list-empty"><MessageSquare/>Không có tin nhắn để hiển thị.</div>}
      {timeline(parts,!mobile||tools,row=><Message key={row.id} row={row} stream={stream===row.id} openImage={openPhoto}/>,openActivity)}
      {waiting&&queued.current&&!parts.some(p=>p.role==='user'&&p.text===queued.current?.text&&p.time>=queued.current.time-1000)&&<div className="optimistic"><Message row={{id:'pending',text:queued.current.text,role:'user',time:queued.current.time}}/></div>}
      {(liveTurn||waiting)&&!pending.length&&<div className={'thinking'+(progress?' working-step':'')} role="status">{progress?<><SquareTerminal size={16}/><span>{progress}</span></>:<><i/><i/><i/>{waiting?'Đang gửi…':desktopWorking&&state.desktopFirst?'Codex đang làm việc trên PC':'Codex đang làm việc'}</>}</div>}
      {wasInterrupted&&<div className="fine align-center">Đã dừng tác vụ.</div>}
    </div>}
  </div>
  <div className="composer-wrap">
   {steerCount>0&&[...steering.current.values()].some(d=>d.prev===id)&&<div className="schedule-receipt" role="status"><LoaderCircle className="spin"/>Đang bổ sung vào lượt này…</div>}
   {!!queue.length&&shared&&!steerCount&&<div className="desktop-queue" role="status">
     <ClockQueue count={queue.length} text={queue[0].text} question={hasQuestion}/>
     {(queue[0].canSteer||checkingHead)&&<button className="queue-action" disabled={checkingHead||!can} onClick={()=>{reviewHead(queue[0]);modal('steerQueued')}}>
       {checkingHead?<LoaderCircle className="spin"/>:'Chuyển hướng'}
     </button>}
   </div>}
   {!!(receipt||book.receipt)&&<button className="schedule-receipt" role="status" onClick={()=>{if(book.receipt&&!receipt)modal('agenda')}}><Check/>{receipt||book.receipt}</button>}
   {delivered&&state.projects.some(s=>s.id===delivered.project)&&<button className="schedule-receipt" disabled={!can||waiting}
       onClick={()=>pickThread(delivered.thread,delivered.project)}><Check/>PC đã nhận tin · Mở chat<ArrowUpRight/></button>}
   {hasApprovals&&<ReplyStrip state={state} current={id} open={openReply}/>}
   {!atBottom&&(news?<button type="button" className="jump jump-news" onClick={bottom}><ArrowDown/>Xem cập nhật</button>:
     <IconButton className="jump" label="Cuộn xuống" onClick={bottom}><ArrowDown/></IconButton>)}
   {checking&&waiting&&<div className="schedule-receipt" role="status"><LoaderCircle className="spin"/>Đang kiểm tra tin vừa gửi với PC…</div>}
   {unconfirmed&&unconfirmed.prev===id&&unconfirmed.project===project&&<div className="desktop-queue" role="status">
     <Clock3/><span><b>Chưa có xác nhận từ PC</b><small>Kiểm tra lịch sử trước khi gửi lại.</small></span>
     <button className="queue-action" disabled={!!text||!!image||waiting} onClick={()=>{
       edit(unconfirmed.text);menu.restore(unconfirmed.references||[]);attach(unconfirmed.image||'');hold(undefined);checks.finish(unconfirmed.rid)
     }}>Khôi phục tin</button>
   </div>}
   {(error||state.status==='error')&&<div className="chat-warning"><ErrorBox text={error||state.error} action={lost?()=>{edit(lost);attach(lostImage.current);setLost('');warn('')}:error?()=>warn(''):undefined} label={lost?'Khôi phục tin':'Đóng'}/></div>}
   {(id||routeChoice)&&!current.archived&&(mobile||desktopChat)&&<div className="chat-context">
      {parent&&parent.project===project?<button className="parallel-return" disabled={waiting} onClick={()=>pickThread(parent.thread,parent.project)} aria-label="Về chat gốc"><ArrowLeft/><span>Chat gốc · {parent.thread.title}</span></button>:
       <button onClick={()=>modal('reader')}>{desktopChat?<Monitor/>:<FolderClosed/>}<span>{folder?.name||'Dự án'}</span>{!desktopChat&&!folder?.write&&<LockKeyhole/>}</button>}
      {running&&state.desktopHandoff? <button className="host-choice" aria-label="Dùng chat trên Codex PC" onClick={transfer} disabled={!can||waiting}><Monitor/>{openingAfter?'Mở khi xong':'Chạy nền'}<ChevronRight/></button>:
       routeChoice&&!desktopWorking&&<button className="host-choice" aria-label="Chọn nơi chạy tin nhắn" onClick={()=>modal('sendRoute')} disabled={!can||waiting}><Monitor/>{background?'Chạy nền':'Trên PC'}<ChevronDown/></button>}
      {desktopChat&&id&&<button className={'schedule-trigger'+(scheduled.length?' has-time':'')} aria-label="Hẹn gửi" onClick={()=>modal('schedule')} disabled={!can||waiting||hydrating}><AlarmClock/>{scheduled.length?'Đã hẹn · '+scheduled.length:'Hẹn gửi'}</button>}
    </div>}
   {offerSplit&&<div className="send-route" role="group" aria-label="Gửi khi chat đang bận">
     <button type="button" aria-pressed={preferParallel} disabled={waiting} onClick={()=>routing(true)}><GitBranch/>Chat song song</button>
     <button type="button" aria-pressed={!preferParallel} disabled={waiting} onClick={()=>routing(false)}><ArrowUpRight/>Bổ sung</button>
   </div>}
   {parent&&!parent.inherited&&!offerSplit&&<div className="parallel-info">Chat gốc chưa có lượt hoàn tất để kế thừa.</div>}
   {current.archived?<div className="archived-note"><History/>Đọc lại hội thoại đã lưu trữ trên PC.</div>:<div className="composer">
    {menu.menu}
    {!mobile&&<input type="file" ref={picker} hidden accept="image/png,image/jpeg,image/webp,image/bmp,image/avif" onChange={e=>{chooseImage(e.target.files?.[0]);e.target.value=''}}/>}
    {image&&<div className="attached-image"><img src={image} alt="Ảnh đang đính kèm"/><span>1 ảnh · {Math.ceil(image.length*.75/1024)} KB<small>Chỉ tải lên khi bạn gửi</small></span><IconButton label="Gỡ ảnh" onClick={()=>attach('')}><X/></IconButton></div>}
    <textarea ref={box} onPaste={e=>{const file=e.clipboardData.files[0];if(file?.type.startsWith('image/')){e.preventDefault();chooseImage(file)}}} rows={1} maxLength={24000} value={text} disabled={!can||waiting}
      placeholder={split?'Gửi vào chat mới, giữ chat gốc chạy…':liveTurn?'Bổ sung yêu cầu cho Codex…':'Nhắn cho Codex, gõ / hoặc @'} aria-label="Tin nhắn cho Codex"
      aria-autocomplete="list" aria-controls={menu.active?'composer-hints':undefined} aria-activedescendant={menu.option}
      onCompositionStart={()=>{typing.current=true;if(!mobile)menu.close()}} onCompositionEnd={e=>{typing.current=false;menu.locate(e.currentTarget)}}
      onBlur={()=>{typing.current=false}}
      onSelect={e=>{if(!typing.current)menu.locate(e.currentTarget)}} onClick={e=>{if(!typing.current)menu.locate(e.currentTarget,true)}}
      onKeyUp={e=>{if(!typing.current&&['ArrowLeft','ArrowRight','Home','End'].includes(e.key))menu.locate(e.currentTarget)}}
      onChange={e=>menu.update(e.target,typing.current&&!mobile)} onKeyDown={e=>{
       if(typing.current||e.nativeEvent.isComposing||e.keyCode===229)return
       if(menu.keyDown(e))return
       if(e.key==='Enter'&&!e.shiftKey&&(!mobile||e.ctrlKey)&&!e.nativeEvent.isComposing){e.preventDefault();sendText()}
      }}/>
    <div className="composer-tools">
     {mobile?<IconButton className="attach-file" label="Thêm vào tin nhắn" disabled={!can||waiting||converting} onClick={()=>modal('plus')}>{converting?<LoaderCircle className="spin"/>:<Plus/>}</IconButton>:<IconButton className="attach-file" label="Đính kèm ảnh" disabled={!can||waiting||converting} onClick={selectImage}>{converting?<LoaderCircle className="spin"/>:<Paperclip/>}</IconButton>}
     {shared&&!syncMode?<button className="follow-desktop" onClick={()=>modal('reader')} aria-label="Theo cài đặt Codex PC"><i/><span>Codex PC</span><ChevronDown/></button>:
      <TurnControls value={mode} disabled={!selected||!!running&&!basicMode||waiting||syncing||!can||hydrating} modal={openMode}/>}
     <span className="grow"/>
     {mobile&&phone?.voiceReady&&<IconButton className="voice-key" label="Nhập bằng giọng nói" disabled={!can||waiting} onClick={startVoice}><Mic/></IconButton>}
     {running&&<IconButton className="stop-btn" label="Dừng tác vụ" onClick={()=>send('stop',{thread:id,project})}><Square fill="currentColor"/></IconButton>}
     {(!running||!!text.trim())&&<IconButton label={split?'Gửi song song':liveTurn?'Bổ sung yêu cầu':'Gửi tin nhắn'} className="send-btn" disabled={!text.trim()||!can||waiting||hydrating||converting} onClick={()=>sendText()}>{waiting?<LoaderCircle className="spin"/>:split?<GitBranch/>:<ArrowUp/>}</IconButton>}
    </div>
   </div>}
   {!mobile&&!current.archived&&<div className="composer-note">{liveTurn?'Gửi thêm hướng dẫn trong khi Codex đang làm việc.':'Enter để gửi · Shift + Enter để xuống dòng'}</div>}
  </div>
 </div>
 const library=state.library?<Library state={state} phone={phone} visible={visible} show={!mobile||!detail} current={id} project={project} connection={connection}
    actions={actions} create={createIn}
    onRows={rows=>{setList(rows);const row=rows.find(t=>t.id===activeId.current);if(row)setCurrent(row)}}/>:listPane
 return <div className="chat-layout" hidden={!visible}>
   {mobile&&phone?<PhoneDrawer visible={visible} open={!detail} setOpen={open=>setDetail(!open)} phone={phone} body={talk}
     settings={settings} connection={connection} replies={()=>openReply()} create={()=>createIn()} pending={state.pending.length}
     scheduled={book.jobs.length} schedules={desktopChat?()=>modal('agenda'):undefined}>{library}</PhoneDrawer>:<>{library}{talk}</>}
   {actions.panel}{actions.notice}
   {dialog==='handoff'&&running&&running.turn===transferTurn.current?<Sheet title="Chuyển về Codex PC" icon={<Monitor/>} close={close}>
      <div className="selected-thread-info"><b>{current.title}</b><small>{folder?.name}</small></div>
      <p>Chat đang chạy nền trong Umi Link. Nếu Codex báo “Đang mở trong ứng dụng khác”, bạn vẫn có thể đọc và gửi bổ sung tại đây.</p>
      {mobile?<p>Đợi lượt này xong hoặc dừng lượt, rồi chọn <b>Thử lại</b> trong Codex trên PC.</p>:
       <Row icon={<Clock3/>} title={openingAfter?'Hủy mở khi xong':'Mở khi xong'} sub={openingAfter?'Giữ nguyên cửa sổ PC sau lượt này.':'Giữ công việc đang chạy. Codex sẽ mở đúng chat khi xong.'} action={()=>handoff(openingAfter?'cancel':'after')}/>}
      <p className="fine">Dừng sẽ kết thúc lượt hiện tại, kể cả câu hỏi đang chờ. Umi Link không tự gửi lại tin.</p>
      <div className="sheet-buttons handoff-actions"><Button onClick={close}>Tiếp tục chạy</Button><Button className="danger" disabled={!can} onClick={()=>handoff('interrupt')}>{mobile?'Dừng để chuyển':'Dừng và mở ngay'}</Button></div>
    </Sheet>:dialog==='sendRoute'&&routeChoice?<Sheet title="Chạy tin nhắn ở đâu?" icon={<Monitor/>} close={close}>
      <Row icon={<Monitor/>} title="Trên Codex PC" sub="Mở đúng chat trên PC để dùng cùng điện thoại. Cửa sổ Codex có thể hiện lên." end={!background?<Check className="color-mint"/>:undefined} action={()=>sendRoute(false)}/>
      <Row icon={<SquareTerminal/>} title="Chạy nền" sub="Giữ nguyên cửa sổ PC. Dùng chat trong Umi Link đến khi lượt này xong." end={background?<Check className="color-mint"/>:undefined} action={()=>sendRoute(true)}/>
      <p className="fine">Lựa chọn được nhớ riêng cho PC này. Nếu Codex không nhận tin, Umi Link tiếp tục chạy nền. Tin hẹn luôn chạy nền.</p>
    </Sheet>:dialog==='steerQueued'&&reviewQueue?<Sheet title="Chuyển hướng tin đang chờ?" icon={<ArrowUpRight/>} close={close}>
      <div className="selected-thread-info"><b>{current.title}</b><small>{reviewQueue.text}</small></div>
      {sameHead&&shared?<><p>Umi Link sẽ thử đưa tin này vào lượt đang chạy. Cửa sổ Codex có thể hiện lên trên PC.</p>
       {hasQuestion&&<p>Câu hỏi vẫn mở. Nếu Codex cần câu trả lời để tiếp tục, hãy dùng thẻ <b>Codex cần bạn trả lời</b>.</p>}</>:<p>Tin đầu hàng đợi đã thay đổi. Hãy kiểm tra lại hội thoại.</p>}
      <div className="sheet-buttons"><Button onClick={close}>Đóng</Button>
        {sameHead&&shared&&<Button className="primary" disabled={!can||checkingHead} onClick={steerQueued}>Chuyển hướng ngay</Button>}</div>
    </Sheet>:(dialog==='schedule'||dialog==='agenda')&&desktopChat?<ScheduleSheet book={book} all={dialog==='agenda'} target={{thread:id,project,title:current.title}} draft={text} image={!!image}
    close={close} visit={job=>pickThread(list.find(t=>t.id===job.thread)||{...newThread,id:job.thread,own:false,title:job.title},job.project)}
    saved={(original,due)=>{if(original===text){edit('');removeDraft(draftKey(project,id))}close();receiptText('Đã hẹn · '+momentLabel(due))}}/>:
    dialog==='activity'&&inspect?<ActivitySheet row={parts.find(v=>v.id===inspect.id)||inspect} thread={id} project={project} close={close}/>:dialog==='reset'?<Sheet title="Bắt đầu cuộc trò chuyện mới?" close={close} icon={<SquarePen/>}>
     <p>Bản nháp hiện tại trong {folder?.name} sẽ được xóa.</p>
     <div className="sheet-buttons"><Button onClick={close}>Giữ bản nháp</Button><Button className="primary" onClick={()=>{close();edit('');attach('');attachments.current.delete(project+':');removeDraft(draftKey(project));setDetail(true)}}>Trò chuyện mới</Button></div>
   </Sheet>:dialog==='plus'?<Sheet title="Thêm vào cuộc trò chuyện" close={close} icon={<Plus/>}>
     <Row icon={<Slash/>} title="Lệnh nhanh" sub="Gõ / để chọn lệnh hoặc mẫu yêu cầu" action={()=>{close();menu.begin('/')}}/>
     <Row icon={<AtSign/>} title="Nhắc đến bằng @" sub="Tệp, thư mục, kỹ năng và ứng dụng" action={()=>{close();menu.begin('@')}}/>
     {desktopChat&&id&&<Row icon={<AlarmClock/>} title="Hẹn gửi" action={()=>modal('schedule')}/>}
     <Row icon={<ImagePlus/>} color="violet" title={image?'Thay ảnh':'Đính kèm ảnh'} sub="Chọn ảnh trên điện thoại" action={()=>{close();selectImage()}}/>
     {phone?.voiceReady&&<Row icon={<Mic/>} title="Nhập bằng giọng nói" sub="Dùng trình nhận giọng nói của Android" action={()=>{close();startVoice()}}/>}
     <Row icon={<FolderOpen/>} title={id?'Chat mới ở dự án khác':'Chọn dự án'} sub={folder?.name} action={()=>modal('create')}/>
   </Sheet>:dialog==='photo'&&media&&visible?<MediaViewer view={media} close={close}/>:dialog==='reader'?<Sheet title="Tùy chọn hội thoại" icon={<MessageSquare/>} close={close}>
     {(mobile||desktopChat)&&<div className="selected-thread-info"><b>{id?current.title:'Cuộc trò chuyện mới'}</b><small>{folder?.name} · {desktopChat?'Codex PC':folder?.write?'Được sửa tệp':'Chỉ đọc tệp'}</small></div>}
     {shared&&<div className="desktop-note"><Monitor/><span>{current.model&&<b>{modelName(current.model)}{current.effort?' · '+(efforts[current.effort]||current.effort):''}<br/></b>}{syncMode?'Chạm tên mô hình phía trên để đổi. Suy luận và Fast nằm ở ô soạn tin.':'Mô hình, tốc độ và quyền chạy lệnh theo phiên Codex Desktop.'}</span></div>}
     {running&&state.desktopHandoff&&<Row icon={<Monitor/>} title="Dùng chat trên Codex PC" sub="Lượt này đang chạy nền trong Umi Link." action={transfer}/>}
     {routeChoice&&<Row icon={<Monitor/>} title="Nơi chạy tin nhắn" sub={background?'Chạy nền':'Ưu tiên Codex Desktop'} action={()=>modal('sendRoute')}/>}
     {desktopChat&&state.desktopHandoff&&state.desktopRuntime&&!state.desktopFirst&&<p className="fine">Để gửi tin và dùng ngay chat trên PC, bật <b>Ưu tiên Codex Desktop</b> trong Tổng quan của Umi Link trên Windows.</p>}
     {desktopChat&&id&&!current.archived&&<Row title="Hẹn gửi" icon={<AlarmClock/>} action={()=>modal('schedule')}/>}
     {desktopChat&&<Row title="Tin nhắn đã hẹn" icon={<CalendarClock/>} action={()=>modal('agenda')}/>}
     {id&&<Row title="Tìm trong hội thoại" icon={<TextSearch/>} action={()=>{close();startFind(true)}}/>}
     {id&&!running&&<Row title="Tải lại hội thoại" icon={<RefreshCw/>} action={()=>{close();tail.current=true;load(id)}}/>}
     <Row title={id?'Trò chuyện mới trong dự án…':'Chọn dự án làm việc'} icon={<FolderOpen/>} action={()=>modal('create')}/>
     <GroupTitle>Cỡ chữ</GroupTitle>
     <div className="segments">{[14,16,18,20].map(px=><button key={px} style={{fontSize:px}} onClick={()=>{fontSize(px);localStorage.setItem('reader-font',String(px))}} aria-pressed={font===px}>{px===14?'Nhỏ':px===16?'Vừa':px===18?'Lớn':'Rất lớn'}</button>)}</div>
     <Row title="Hiện lệnh và hoạt động" icon={<SquareTerminal/>} sub={tools?'Chạm vào lệnh để mở kết quả.':'Chỉ hiện hoạt động đang chạy.'} action={()=>{showTools(!tools);localStorage.setItem('reader-tools',tools?'no':'yes')}} end={tools?<Check className="color-mint"/>:<ChevronRight/>}/>
   </Sheet>:dialog==='create'?<Sheet title="Trò chuyện mới" close={close} icon={<SquarePen/>}>
      <ProjectChooser desktopChat={desktopChat} projects={state.projects} active={project} select={target=>{if(!id&&target===project){close();setDetail(true)}else pickThread(newThread,target)}}/>
   </Sheet>:dialog==='projects'?<Sheet title="Chọn dự án" close={close} icon={<FolderClosed/>}>
     <div className="option-list">{state.projects.map(f=><Row key={f.id} title={f.name} icon={<FolderClosed/>} color="gold" sub={desktopChat?'Theo quyền Codex PC':f.write?'Được sửa tệp':'Chỉ đọc'} end={f.id===project?<Check className="color-mint"/>:<ChevronRight/>} action={()=>switchProject(f.id)}/>)}</div>
     {!mobile?<Button className="full" onClick={()=>{close();manage()}}><Plus/>Quản lý dự án</Button>:<p className="fine">Thêm thư mục hoặc đổi quyền trong mục Dự án trên PC.</p>}
   </Sheet>:['model','effort','speed'].includes(dialog)?<TurnSheet type={dialog} chooseModel={()=>openMode('model')} models={state.models} value={mode} desktop={syncMode?{apply:applyMode,busy:syncing,error:modeProblem,basic:basicMode}:undefined} close={close}/>:null}
 </div>
}
function MonitorIcon(){return <SquareTerminal/>}
