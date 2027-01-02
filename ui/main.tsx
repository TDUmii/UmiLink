import {useEffect,useRef,useState} from 'react'
import {createRoot} from 'react-dom/client'
import {CircleAlert, CircleCheck, LoaderCircle, X} from 'lucide-react'
import {Desktop} from './Desktop'
import {Mobile} from './Mobile'
import {Chat} from './Chat'
import {ReplySheet} from './Replies'
import './replies.css'
import {QuotaBar} from './Quota'
import type {Alerts,Quota,FinishedChat} from './link'
import {Brand,IconButton} from './Shared'
import {empty,mobile,send,usePackets,type State,type PC,type Phone,type Page} from './link'
import './style.css'
import './phone-chat.css'
import './activity.css'
import './computer.css'
import './onboarding.css'
import './conversation.css'
import './media.css'
import './thread-actions.css'
import {ThreadJobCenter} from './ThreadJobs'
import {AccessConsent} from './PcAccess'
import type {Controls} from './link'

function App(){
 const [pc,setPC]=useState<PC>(),[phone,setPhone]=useState<Phone>(),[state,sync]=useState<State>(empty)
 const [shareQuota,allowQuota]=useState(false)
 const [controls,setControls]=useState<Controls>()
 const [alerts,setAlerts]=useState<Alerts>({enabled:true,granted:false,running:false})
 const [reply,selectReply]=useState('')
 const openReply=(ticket?:string)=>{const key=ticket||state.pending[0]?.ticket;if(key){setDetail(true);selectReply(key)}}
 const [quota,setQuota]=useState<Quota>()
 const [page,go]=useState<Page>('home'),[active,select]=useState(''),[detail,setDetail]=useState(mobile)
 const [usbBusy,usbWait]=useState(false),[light,theme]=useState(localStorage.getItem('theme')==='light')
 const [notification,toast]=useState<{text:string;error:boolean}|null>(null)
 const [results,completed]=useState<FinishedChat[]>([])
 const [target,visit]=useState<FinishedChat>()
 const latest=results[0]
 function dismiss(){completed(old=>old.slice(1))}
 useEffect(()=>{
   if(!latest)return
   const hide=window.setTimeout(dismiss,8500)
   return()=>window.clearTimeout(hide)
 },[latest])
 function openResult(row:FinishedChat){
   if(!mobile||row.host!==known.current)return
   go('chats');setDetail(true);visit(row)
   completed(old=>old.filter(x=>x.host!==row.host||x.thread!==row.thread))
 }
 const timer=useRef(0),last=useRef(''),known=useRef('')
 function notify(text:string,error=false){
  toast({text,error});clearTimeout(timer.current);timer.current=window.setTimeout(()=>toast(null),error?6200:2700)
 }
 const online=!mobile||phone?.status==='online'
 const host=mobile?phone?.selected||'':pc?.network.host||''
 // A newly restarted PC sends manual folders before its Codex library. Hold the
 // previous project, with sending disabled, until that first listing is complete.
 const preferred=active||localStorage.getItem('project:'+host)||''
 const indexing=!!state.library&&state.libraryReady===false
 const project=preferred&&(indexing||state.projects.some(f=>f.id===preferred))?preferred:state.projects[0]?.id||''
 function choose(id:string){select(id);if(!mobile)setDetail(false);localStorage.setItem('project:'+host,id)}
 usePackets(p=>{
  if(p.kind==='quota')setQuota(p.quota)
  else if(p.kind==='desktopPolicy'){
   allowQuota(!!p.shareQuota)
   if(!p.shareQuota){setQuota(undefined)}
  }
  else if(p.kind==='controls'&&(!mobile||!p.host||p.host===known.current))setControls(p as unknown as Controls)
  else if(p.kind==='accessResult'&&p.host===known.current&&['granted','declined','expired'].includes(p.status)){
    notify(p.status==='granted'?'PC đã cấp quyền.':p.status==='expired'?'Yêu cầu cấp quyền đã hết hạn.':'PC đã từ chối yêu cầu.',p.status!=='granted')
  }
  else if(p.kind==='powerError'&&p.rid!=='enroll'&&!document.querySelector('.power-target')&&
    document.querySelector<HTMLElement>('.yoga-card')?.dataset.rid!==p.rid)notify(p.message,true)
  else if(p.kind==='powerAck'&&p.cancelled)notify('Đã hủy thao tác nguồn.')
  else if(p.kind==='alertSettings'){setAlerts(p as unknown as Alerts);if(p.finished===false)completed([])}
  else if(mobile&&(p.kind==='turnAlert'||p.kind==='focusFinished')&&p.host===known.current&&p.thread&&p.project){
   const row={host:p.host,project:p.project,thread:p.thread}
   if(p.kind==='focusFinished')openResult(row)
   else completed(old=>[...old.filter(x=>x.thread!==row.thread),row].slice(-8))
  }
  else if(p.kind==='focusJobs'&&p.host===known.current){go('chats');setDetail(true)}
  else if(p.kind==='focusReply'&&p.host===known.current&&p.ticket){go('chats');setDetail(true);selectReply(p.ticket)}
  else if(p.kind==='desktopActivity')sync(prev=>({...prev,desktopActive:p.threads}))
  else if(p.kind==='state')sync(p as unknown as State)
  else if(p.kind==='local')setPC(p as unknown as PC)
  else if(p.kind==='mobile'){
    const next=p as unknown as Phone
    if(next.status!=='online'){setControls(undefined);allowQuota(false);setQuota(undefined)}
    if(known.current&&next.selected!==known.current){
      selectReply('');sync(empty);select('');allowQuota(false);setQuota(undefined);setControls(undefined);toast(null);completed([]);visit(undefined)
      known.current='';setDetail(true);go('home')
    }
    if(next.status==='online'&&(last.current!=='online'||known.current!==next.selected)){
     if(known.current!==next.selected){
      select('');setDetail(true);selectReply('');setQuota(undefined);sync(empty);known.current=next.selected;go('chats')
     }
    }
    if(!next.selected&&next.status!=='online'&&known.current){sync(empty);known.current='';setDetail(false);allowQuota(false);selectReply('');setQuota(undefined);go('home')}
    last.current=next.status
    setPhone(next)
  }else if(p.kind==='stats')setPhone(old=>old?{...old,stats:p.link}:old)
  else if(p.kind==='toast')notify(p.message)
  else if(p.kind==='usbBusy')usbWait(p.value)
  else if(p.kind==='error'&&p.op!=='threadJobs'&&p.op!=='deliveryStatus'&&!(p.op==='decision'&&reply)&&(!p.rid||page!=='chats'||!detail&&mobile))notify(p.message,true)
 })
 useEffect(()=>{
   const full=()=>notify('Đã có 32 bản nháp. Hãy gửi hoặc xóa bớt một bản rồi đổi máy.',true)
   window.addEventListener('umi-draft-full',full)
   send('ready')
   return()=>window.removeEventListener('umi-draft-full',full)
 },[])
 const mode=()=>{theme(!light);localStorage.setItem('theme',light?'dark':'light')}
 const chat=<ThreadJobCenter key={mobile?known.current||'phone':'desktop'} host={mobile?phone?.selected||'':'windows'} online={online} enabled={!!state.threadJobs&&(!mobile||!!controls?.desktopChat)} canNotify={!!alerts.jobs&&!!alerts.granted&&!!alerts.running}>
  <Chat state={state} desktopChat={!mobile||!!controls?.desktopChat} visible={page==='chats'&&online} project={project} choose={choose} phone={phone} detail={detail} setDetail={setDetail} online={online} manage={()=>go('projects')} connection={()=>{setDetail(true);go('home')}} settings={()=>{setDetail(true);go('settings')}} quota={mobile?<QuotaBar q={quota} enabled={shareQuota}/>:undefined} openReply={openReply}
   result={target} consumeResult={()=>visit(undefined)}/>
 </ThreadJobCenter>
 return <div className={'app '+(mobile?'mobile':'desktop')+(light?' light':'')}>
  {mobile&&phone?<Mobile quota={quota} shareQuota={shareQuota} controls={controls} phone={phone} state={state} page={page} go={go} light={light} theme={mode} inChat={detail} back={()=>setDetail(true)} alerts={alerts}>
    {chat}
   </Mobile>:pc?<Desktop pc={pc} state={state} page={page} go={go} usbBusy={usbBusy} light={light} theme={mode} choose={choose} openReply={openReply} quota={quota}>{chat}</Desktop>:
    <div className="boot"><Brand/><LoaderCircle className="spin"/></div>}
  <ReplySheet key={host} host={host} connection={phone?.connection||phone?.via} state={state} online={online} ticket={reply} select={selectReply} close={()=>selectReply('')} notify={notify}/>
  {!mobile&&pc?.accessRequest&&<AccessConsent key={pc.accessRequest.ticket} request={pc.accessRequest}/>}
  {mobile&&latest&&online&&latest.host===host&&!reply&&!controls?.pending&&<div className="finish-notice" role="status">
   <CircleCheck/><span>Codex đã làm xong{results.length>1?' · '+results.length:''}</span>
   <button onClick={()=>openResult(latest)} aria-label="Xem kết quả Codex">Xem</button>
   <IconButton label="Đóng thông báo hoàn tất" onClick={dismiss}><X/></IconButton>
  </div>}
  {notification&&<div role="status" className={'toast '+(notification.error?'error':'')}>{notification.error?<CircleAlert/>:<CircleCheck/>}<span>{notification.text}</span><IconButton label="Đóng thông báo" onClick={()=>toast(null)}><X/></IconButton></div>}
 </div>
}
createRoot(document.getElementById('root')!).render(<App/>)
