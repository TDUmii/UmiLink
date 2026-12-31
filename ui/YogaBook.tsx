import {useEffect,useMemo,useRef,useState} from 'react'
import {Check,LoaderCircle,Moon,RefreshCw,Tablet} from 'lucide-react'
import {Button,IconButton} from './Shared'
import {senderForPc,uid,usePackets,type Controls} from './link'

type Reading='awake'|'asleep'|'unknown'
type Request={rid:string;sleep:boolean}

// Both entry points share one request, even when the power sheet covers the
// connection page. No background polling and never resend a sleep request.
export function useYogaBook(host:string,controls:Controls|undefined,visible:boolean){
 const eligible=!!(visible&&host&&controls?.power&&controls.registered&&!controls.pending&&typeof controls.yogaBook==='boolean')
 const enabled=eligible&&controls?.yogaBook===true
 // Switching a live connection to USB need not emit an offline event. The
 // monitor scope is created once per authenticated wire, including when
 // metrics are disabled. Only a status read can cross this boundary.
 const connection=controls?.monitor?.scope
 const send=useMemo(()=>senderForPc(host),[host])
 const current=useRef<Request|undefined>(undefined)
 const [request,setRequest]=useState<Request>()
 const [reading,read]=useState<Reading>()
 const [problem,fail]=useState('')
 const clear=()=>{current.current=undefined;setRequest(undefined)}
 const start=(sleep=false)=>{
  if(!enabled||current.current||(sleep&&reading!=='awake'))return
  const q={rid:uid(),sleep}
  current.current=q;setRequest(q);fail('')
  if(sleep)send('powerRequest',{rid:q.rid,action:'yogaSleep'})
  else send('yogaStatus',{rid:q.rid})
 }
 usePackets(p=>{
  const q=current.current
  if(!q||p.rid!==q.rid||p.host&&p.host!==host)return
  if(p.kind==='powerError'||p.kind==='error'){
   clear();read(undefined);fail(p.message||'Chưa lấy được trạng thái Yoga Book.')
  }else if(p.kind==='yogaState'){
   clear()
   if(p.state==='asleep'||p.state==='awake')read(p.state)
   else{read('unknown');fail('Chưa xác định được trạng thái. Hãy kiểm tra lại.')}
  }
 })
 useEffect(()=>{
  clear();fail('');read(undefined)
  if(!enabled)return
  const refresh=()=>{if(!document.hidden)start()}
  refresh()
  document.addEventListener('visibilitychange',refresh)
  return()=>{
   document.removeEventListener('visibilitychange',refresh)
   if(current.current?.sleep)send('dismissPower',{rid:current.current.rid})
   current.current=undefined
  }
 },[enabled,send,connection])
 useEffect(()=>{
  if(!request)return
  const timer=setTimeout(()=>{
   if(current.current!==request)return
   if(request.sleep)send('dismissPower',{rid:request.rid})
   clear();read(undefined);fail('Chưa nhận được phản hồi. Hãy kiểm tra lại trạng thái.')
  },request.sleep?74000:14000)
  return()=>clearTimeout(timer)
 },[request,send])
 if(!eligible)return null
 const asleep=reading==='asleep'
 const status=!enabled?'USB đang tắt':request?request.sleep?'Đang xác nhận…':'Đang kiểm tra…':problem?'Cần kiểm tra':asleep?'Đã ngủ':reading==='awake'?'Đang thức':'Đang kiểm tra…'
 return <section className={'yoga-card'+(asleep?' sleeping':'')} aria-label="Yoga Book qua USB" data-rid={request?.rid}>
  <div className="yoga-row">
   <span className="yoga-glyph">{asleep?<Moon/>:<Tablet/>}</span>
   <div className="yoga-device"><strong>Yoga Book</strong><span role="status">{asleep&&!request&&<Check/>}{status}{enabled&&!request&&<small> · USB</small>}</span></div>
   {enabled&&<IconButton label="Kiểm tra Yoga Book" disabled={!!request} onClick={()=>start()}><RefreshCw className={request&&!request.sleep?'spin':''}/></IconButton>}
   {enabled&&reading==='awake'&&<Button className="yoga-sleep" aria-label="Cho Yoga Book ngủ" disabled={!!request} onClick={()=>start(true)}>
    {request?.sleep?<LoaderCircle className="spin"/>:<Moon/>}Cho ngủ</Button>}
  </div>
  {(!enabled||problem)&&<div className="yoga-note" role="alert">{enabled?problem:'Bật kết nối USB trên PC để điều khiển Yoga Book.'}</div>}
 </section>
}
