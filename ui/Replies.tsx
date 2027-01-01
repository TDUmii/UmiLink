import {useEffect,useLayoutEffect,useRef,useState} from 'react'
import {Check,ChevronDown,ChevronRight,LoaderCircle,MessageCircleQuestion,ShieldCheck,SendHorizontal} from 'lucide-react'
import {send,uid,usePackets,type Approval,type State} from './link'
import {useReceiptChecks} from './receipts'
import {Button,ErrorBox,Sheet} from './Shared'

function topic(a:Approval){
 return a.type==='question'?'Codex cần bạn trả lời':a.type==='command'?'Cho phép chạy lệnh?':'Cho phép sửa tệp?'
}
function context(a:Approval,state:State){
 const folder=state.projects.find(f=>f.id===a.project)?.name
 return [a.source==='desktop'?'Codex Desktop':folder||'Codex',a.title||(a.source==='desktop'?folder:'')].filter(Boolean).join(' · ')
}
function label(a:Approval){
 return a.questions[0]?.secret?'Câu hỏi cần xác nhận trên PC':a.questions[0]?.text||a.reason||a.detail||topic(a)
}
export function ReplyStrip({state,current,open}:{state:State;current:string;open:(ticket?:string)=>void}){
 const a=state.pending.find(v=>current&&v.thread===current)||state.pending[0]
 if(!a)return null
 return <button type="button" className="reply-strip" onClick={()=>open(a.ticket)} aria-label={'Cần phản hồi · '+state.pending.length}>
   <span className="reply-orb">{a.type==='question'?<MessageCircleQuestion/>:<ShieldCheck/>}</span>
   <span className="reply-strip-copy" role="status"><b>{topic(a)}</b><small>{label(a)}</small></span>
   {state.pending.length>1&&<span className="reply-count">{state.pending.length}</span>}<ChevronRight/>
 </button>
}
type Answer={values:Record<string,string>;custom:Record<string,boolean>}
interface Props {host:string;connection?:string;state:State;online:boolean;ticket:string;select:(key:string)=>void;close:()=>void;notify:(s:string,error?:boolean)=>void}
// Keep unsent answers in memory, scoped to this PC and the live request.
export function ReplySheet(props:Props){
 const [drafts,save]=useState<Map<string,Answer>>(()=>new Map())
 useEffect(()=>{
  const live=new Set(props.state.pending.map(p=>p.ticket))
  if(props.ticket)live.add(props.ticket)
  save(old=>{if([...old.keys()].every(k=>live.has(k)))return old
    return new Map([...old].filter(([k])=>live.has(k)))})
 },[props.state.pending,props.ticket])
 const key=props.ticket
 if(!key)return null
 return <ReplyForm key={key} {...props} model={drafts.get(key)||{values:{},custom:{}}}
   save={value=>save(old=>new Map(old).set(key,value))}/>
}
function keepInputVisible(){
 requestAnimationFrame(()=>{
  const field=document.activeElement
  if(field instanceof HTMLTextAreaElement&&field.classList.contains('reply-input'))
   field.scrollIntoView({block:'nearest',inline:'nearest'})
 })
}
function ReplyForm({host,connection,state,online,ticket,select,close,notify,model,save}:Props&{model:Answer;save:(value:Answer)=>void}){
 const body=useRef<HTMLDivElement>(null)
 const [picking,pick]=useState(false)
 const [error,warn]=useState('')
 const [choiceToken,offer]=useState('')
 const [busy,loading]=useState(false),[skip,confirmSkip]=useState(false)
 const [phase,stage]=useState('')
 const waiting=useRef(''),timer=useRef(0),due=useRef(0)
 const checks=useReceiptChecks(host,connection,online,!!state.deliveryReceipts)
 const [notice,inform]=useState('')
 function stopChecking(){
   clearTimeout(timer.current)
   checks.finish(waiting.current)
   waiting.current='';loading(false);stage('');inform('')
 }
 function uncertain(){
   clearTimeout(timer.current);loading(false);confirmSkip(false)
   inform('Chưa có xác nhận cho lần trả lời này. Hãy kiểm tra câu hỏi trên PC trước khi gửi lại.')
 }
 function waitForReceipt(rid:string,ms:number){
   clearTimeout(timer.current);due.current=performance.now()+ms
   timer.current=window.setTimeout(()=>{if(waiting.current===rid)uncertain()},ms)
 }
 const current=state.pending.find(p=>p.ticket===ticket)
 const snapshot=useRef<Approval>(undefined)
 if(current)snapshot.current=current
 const a=current||snapshot.current
 const next=state.pending.filter(c=>c.ticket!==ticket)
 const question=a?.type==='question'
 const ready=a?.canAccept&&(!question||a.questions.length>0&&a.questions.every(q=>!q.secret&&typeof model.values[q.id]==='string'&&!!model.values[q.id].trim()))
 const dismiss=()=>{if(!busy)close()}
 const choose=(s:string)=>{if(busy)return;select(s);warn('');offer('');pick(false);confirmSkip(false)}
 useEffect(()=>{
  window.addEventListener('resize',keepInputVisible)
  window.visualViewport?.addEventListener('resize',keepInputVisible)
  return()=>{window.clearTimeout(timer.current);window.removeEventListener('resize',keepInputVisible);window.visualViewport?.removeEventListener('resize',keepInputVisible)}
 },[])
 useEffect(()=>{if(error||skip||choiceToken||notice||phase)body.current?.querySelector('.error-box,[role="alert"],[role="status"]')?.scrollIntoView({block:'nearest'})},[error,skip,choiceToken,notice,phase])
 useLayoutEffect(()=>{
  offer('')
  if(!online){warn('');return}
  if(!waiting.current)return
  stage('Đang kiểm tra xác nhận từ PC…')
  // Reconnection can happen after the original form timeout. Allow the
  // read-only lookup to settle before enabling a second submission.
  if(state.deliveryReceipts){
    loading(true);inform('')
    waitForReceipt(waiting.current,Math.max(5000,due.current-performance.now()))
  }
 },[online])
 function set(key:string,value:string,custom:boolean){
   if(busy)return
   if(waiting.current)stopChecking()
   save({values:{...model.values,[key]:value},custom:{...model.custom,[key]:custom}})
   if(custom)keepInputVisible()
   warn('');offer('');confirmSkip(false)
 }
 const finish=()=>{
   stopChecking();confirmSkip(false)
   save({values:{},custom:{}})
   if(next.length){select(next[0].ticket);pick(false);warn('')}else close()
 }
 usePackets(p=>{
   if(!waiting.current||p.rid!==waiting.current)return
   if(p.ticket&&p.ticket!==ticket)return
   if(p.kind==='deliveryState'){
     if(p.state==='unknown')uncertain()
     else if(busy)stage(p.state==='pending'?'PC đã nhận yêu cầu. Đang kiểm tra kết quả…':'Đang kiểm tra xác nhận từ PC…')
   }else if(p.kind==='decisionProgress'&&p.ticket===ticket){
     stage(p.phase==='filled'?'PC đã nhập câu trả lời. Đang kiểm tra nút Gửi…':'Đang chờ Codex PC xác nhận…')
   }else if(p.kind==='decisionAck'&&p.ticket===ticket){
    notify(p.accepted?(a?.next?'Đã chọn. Đang chờ câu tiếp theo.':question?'Đã gửi câu trả lời cho Codex.':'Đã cho phép một lần.'):question?'Đã bỏ qua câu hỏi.':'Đã từ chối.')
    finish()
   }else if(p.kind==='error'&&p.ticket===ticket&&a?.source==='desktop'&&question&&!model.custom.reply&&
       typeof p.choiceToken==='string'&&/^[0-9a-f]{24}$/.test(p.choiceToken)){
    stopChecking();offer(p.choiceToken)
   }else if(p.kind==='error'){
    stopChecking();warn(p.message||'Không gửi được. Hãy kiểm tra trên PC.')
   }
 })
 function submit(accept:boolean,visibleToken=''){
   if(!current||!a||!online||busy||waiting.current&&!notice||accept&&!ready)return
   if(!accept&&question&&!skip){confirmSkip(true);return}
   if(waiting.current)stopChecking()
   const rid=waiting.current=uid();loading(true);warn('');stage('');offer('')
   checks.begin({operation:'decision',client:rid,ticket,project:a.project,thread:a.thread})
   send('decision',{rid,ticket,project:a.project,thread:a.thread,accept,answers:accept&&question?model.values:{},
     ...(accept&&a.source==='desktop'&&question&&!model.custom.reply&&a.questions[0]?.options.includes(model.values.reply)
        ?{confirmVisibleChoice:true,...(visibleToken?{choiceToken:visibleToken}:{})}:{}),
     ...(accept&&a.source==='desktop'&&model.custom.reply?{custom:{reply:true}}:{})})
   if(waiting.current===rid)waitForReceipt(rid,a.source==='desktop'?18000:12000)
 }
 if(!a||(!current&&!busy&&online))return <Sheet title="Cần phản hồi" close={close} icon={<Check/>}>
   {notice&&<p className="reply-note" role="status">{notice}</p>}
   {error?<><ErrorBox text={error}/>{model.values.reply&&<textarea className="reply-input" readOnly rows={3} aria-label="Câu trả lời chưa xác nhận" value={model.values.reply}/>}</>:<p>Yêu cầu này đã được xử lý hoặc không còn mở trên PC.</p>}
   {next.length>0&&<Button className="primary full" onClick={()=>choose(next[0].ticket)}>Yêu cầu tiếp theo<ChevronRight/></Button>}
 </Sheet>
 return <Sheet title={question?'Trả lời Codex':'Xác nhận yêu cầu'} close={dismiss} icon={question?<MessageCircleQuestion/>:<ShieldCheck/>}>
  <div className="reply-body" ref={body}>
   {state.pending.length>1?<button className="reply-switch" disabled={busy} aria-expanded={picking} onClick={()=>pick(!picking)}>
    <span>{context(a,state)}</span><b>{state.pending.length} yêu cầu</b><ChevronDown/>
   </button>:<div className="reply-context">{context(a,state)}</div>}
   {picking?<div className="reply-list">{state.pending.map(c=><button className={'reply-list-item'+(ticket===c.ticket?' picked':'')} key={c.ticket} onClick={()=>choose(c.ticket)}>
    <span><small>{context(c,state)}</small><b>{label(c)}</b></span>{ticket===c.ticket?<Check/>:<ChevronRight/>}</button>)}</div>:<>
    {question?a.questions.map((q,index)=>{
      const value=typeof model.values[q.id]==='string'?model.values[q.id]:'',custom=model.custom[q.id]===true||!q.options.length
      return <fieldset disabled={busy} key={q.id} className="reply-question">
       <legend>{a.questions.length>1&&<span>{index+1} / {a.questions.length}</span>}{q.header&&<small>{q.header}</small>}{q.text}</legend>
       {q.secret?<p>Hãy trả lời nội dung riêng tư này trên PC.</p>:<>
         {q.options.map((s,i)=>{
            const checked=!custom&&value===s
            return <button className={'reply-option'+(checked?' checked':'')} key={i} type="button" aria-pressed={checked}
              onClick={()=>set(q.id,s,false)}>
               <span className="reply-radio">{checked&&<Check/>}</span>
               <span><b>{s}</b>{q.descriptions?.[i]&&<small>{q.descriptions[i]}</small>}</span>
            </button>
         })}
         <textarea className="reply-input" onFocus={keepInputVisible} rows={custom?3:1} maxLength={4096} aria-label={'Trả lời câu '+(index+1)}
          value={custom?value:''} placeholder={q.options.length?'Hoặc tự viết câu trả lời…':'Nhập câu trả lời…'}
          onChange={e=>set(q.id,e.target.value,true)}/>
       </>}
      </fieldset>
    }):<div className="reply-permission"><h3>{topic(a)}</h3>{a.reason&&<p>{a.reason}</p>}{a.detail&&<pre className="scroll">{a.detail}</pre>}</div>}
    {!a.canAccept&&<p className="reply-note">{question?'Không thể gửi biểu mẫu này từ điện thoại. Hãy kiểm tra trên PC.':'Quyền hiện tại chưa cho phép thao tác này. Bạn vẫn có thể từ chối.'}</p>}
    {error&&<ErrorBox text={error}/>}
    {choiceToken&&<div className="reply-visible" role="alert">
      <b>Codex đang ở nền trên PC</b>
      <p>Gửi “{model.values.reply}” có thể đưa cửa sổ Codex lên trước.</p>
      <Button className="primary full" onClick={()=>submit(true,choiceToken)} disabled={!ready||!online||busy}>Vẫn gửi lựa chọn</Button>
    </div>}
    {!online?<p className="reply-note" role="status">{waiting.current?'Đang kết nối lại để kiểm tra lần trả lời vừa rồi…':'Đang kết nối lại. Kiểm tra câu hỏi rồi gửi khi PC trực tuyến.'}</p>:
      (busy&&phase||notice)&&<p className="reply-note" role="status">{notice||phase}</p>}
    {skip&&<p className="reply-note" role="alert">Bỏ qua sẽ đóng câu hỏi này mà không gửi câu trả lời.</p>}
   </>}
  </div>
  {!picking&&choiceToken&&<div className="reply-actions">
    <Button className="ghost" onClick={dismiss}>Để sau</Button>
    <Button onClick={()=>offer('')}>Xem lại</Button>
  </div>}
  {!picking&&!choiceToken&&<div className="reply-actions">
      <Button className={skip?'danger':'ghost'} disabled={!online||busy} onClick={()=>submit(false)}>{question?(skip?'Xác nhận bỏ qua':'Bỏ qua'):'Từ chối'}</Button>
      {skip?<Button onClick={()=>confirmSkip(false)}>Quay lại</Button>:<Button className="primary" disabled={!ready||!online||busy} onClick={()=>submit(true)}>
       {busy?<LoaderCircle className="spin"/>:question?<SendHorizontal/>:<ShieldCheck/>}{busy?phase?'Chờ xác nhận…':'Đang gửi…':question?(a.next?'Tiếp tục':'Gửi trả lời'):'Cho phép một lần'}
      </Button>}
  </div>}
 </Sheet>
}
