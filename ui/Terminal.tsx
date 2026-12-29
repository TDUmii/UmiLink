import {useEffect,useRef,useState} from 'react'
import {Check,ChevronRight,Copy,LoaderCircle,ShieldCheck,SquareTerminal} from 'lucide-react'
import {copy,mobile,send,transport,uid,usePackets} from './link'
import {Button,IconButton,Sheet} from './Shared'

type Result={message?:string;output?:string;exitCode?:number|null;cut?:boolean}
type Approval={ticket:string;name:string;command:string;via:string}
export function TerminalConsent(){
 const [request,ask]=useState<Approval>(),[armed,enable]=useState(false)
 const current=useRef('')
 const command=useRef<HTMLPreElement>(null),[read,markRead]=useState(false)
 usePackets(p=>{
  if(mobile)return
  if(p.kind==='terminalConsent'){
    enable(false);markRead(false);current.current=p.ticket;ask({ticket:p.ticket,name:p.name,command:p.command,via:p.via})
  }
  if(p.kind==='terminalDismiss'&&current.current===p.ticket){current.current='';ask(undefined);enable(false)}
 })
 useEffect(()=>{
   if(!request)return
   const node=command.current
   if(node){node.scrollTop=0;markRead(node.scrollHeight<=node.clientHeight+1)}
   const timer=window.setTimeout(()=>enable(true),950)
   return()=>clearTimeout(timer)
 },[request])
 function answer(accept:boolean){
   if(!request||current.current!==request.ticket||accept&&(!armed||!read))return
   current.current='';send('terminalDecision',{ticket:request.ticket,accept});ask(undefined);enable(false)
 }
 return !request?null:<Sheet title="Cho phép chạy PowerShell?" icon={<ShieldCheck/>} close={()=>answer(false)} wide>
  <div className="terminal-body">
    <b>{request.name} · {transport(request.via)}</b>
    <pre ref={command} tabIndex={0} className="terminal-command scroll" dir="ltr"
      onScroll={e=>{const el=e.currentTarget;if(el.scrollTop+el.clientHeight>=el.scrollHeight-2)markRead(true)}}>{request.command}</pre>
    {!read&&<p className="terminal-warn">Cuộn đến cuối để xem toàn bộ lệnh trước khi duyệt.</p>}
    <p>Lệnh chạy bằng tài khoản Windows của bạn và có thể thay đổi tệp. Kết quả sẽ gửi về điện thoại này.</p>
    <div className="sheet-buttons"><Button onClick={()=>answer(false)}>Từ chối</Button>
      <Button className="primary allow-once" disabled={!armed||!read} onClick={()=>answer(true)}><Check/>Chạy một lần</Button></div>
  </div>
 </Sheet>
}

export function TerminalSheet({name,kid,enabled,close}:{name:string;kid?:string;enabled:boolean;close:()=>void}){
 const [command,edit]=useState(''),[busy,wait]=useState(false),[result,show]=useState<Result>()
 const token=useRef(''),timeout=useRef(0)
 useEffect(()=>()=>clearTimeout(timeout.current),[])
 useEffect(()=>{if(!enabled){clearTimeout(timeout.current);token.current='';wait(false);show(undefined);edit('')}},[enabled])
 usePackets(p=>{
    if(!token.current||p.rid!==token.current||!['terminalResult','error'].includes(p.kind))return
    token.current='';clearTimeout(timeout.current);wait(false);show({message:p.message,output:p.output,exitCode:p.exitCode,cut:p.cut})
 })
 const invalid=!command.trim()||command.length>1200||/[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]/u.test(command)
 function run(){
   if(invalid||!enabled||token.current)return
   const rid=token.current=uid()
   wait(true);show(undefined)
   timeout.current=window.setTimeout(()=>{if(token.current===rid){token.current='';wait(false);show({message:'Chưa nhận được kết quả. Hãy kiểm tra máy nhận trước khi chạy lại.'})}},92000)
   send(mobile?'terminalRun':'terminalPhone',{kid,rid,command})
 }
 return <Sheet title={mobile?'PowerShell trên PC':'Terminal Android'} icon={<SquareTerminal/>} close={close} wide>
  <div className="terminal-body">
   <div className="terminal-target"><ShieldCheck/><strong>{name}</strong></div>
   {!enabled?<p>Trên PC, vào <b>Thiết bị</b> rồi bật <b>Terminal</b> cho điện thoại này. Cả hai máy cần bản Umi Link mới.</p>:<>
    <p>{mobile?'PC phải duyệt từng lệnh. PowerShell chạy bằng quyền người dùng.':'Mở Umi Link trên điện thoại để duyệt. Lệnh chạy trong tiến trình Android cách ly, không dùng root.'}</p>
    <label className="terminal-entry"><ChevronRight/><textarea rows={3} spellCheck={false} autoCorrect="off" autoCapitalize="none"
     aria-label="Dòng lệnh" maxLength={1200} value={command} disabled={busy} dir="ltr"
     placeholder={mobile?'Get-Date':'uname -a'} onChange={e=>edit(e.currentTarget.value)}/></label>
    {command&&invalid&&<p className="terminal-warn">Dùng một dòng, bỏ ký tự điều khiển hoặc ký tự ẩn.</p>}
    <Button className="primary full" onClick={run} disabled={invalid||busy}>
     {busy?<><LoaderCircle className="spin"/>Chờ máy nhận xác nhận…</>:<><SquareTerminal/>Gửi để duyệt</>}
    </Button>
    {busy&&<p className="fine">Đóng bảng này sẽ ẩn kết quả. Máy nhận vẫn có thể duyệt lệnh.</p>}
    {result&&<div className="terminal-result" role="status">
     {result.message?<p className="terminal-warn">{result.message}</p>:<>
      <div className="across"><b>{result.exitCode===0?'Đã chạy xong':'Mã thoát '+(result.exitCode??'—')}</b>
       {!!result.output&&<IconButton label="Sao chép kết quả" onClick={()=>copy(result.output||'')}><Copy/></IconButton>}</div>
      <pre className="terminal-command scroll" dir="ltr">{result.output||'Không có nội dung trả về.'}</pre>
      {result.cut&&<p className="fine">Đã rút gọn sau 32.000 ký tự.</p>}
     </>}
    </div>}
   </>}
  </div>
 </Sheet>
}
