import {useEffect,useRef,useState} from 'react'
import {Camera,Check,Globe2,LoaderCircle,MonitorPlay,Power,ShieldCheck,SquareTerminal,Volume2} from 'lucide-react'
import {Button,ErrorBox,ProgressLine,Row,Sheet,Switch} from './Shared'
import {send,senderForPc,transport,uid,usePackets,type AccessKey,type Controls,type PC,type Phone} from './link'

const definitions={
 desktopChat:{icon:ShieldCheck,name:'Toàn quyền Codex',note:'Dùng phiên Codex đang mở trên PC, kể cả sửa tệp, hẹn gửi và xóa hội thoại. Lệnh có thể vượt phạm vi thư mục khi phiên PC có toàn quyền.'},
 terminal:{icon:SquareTerminal,name:'Terminal',note:'Yêu cầu chạy lệnh trên thiết bị kia. Mỗi lệnh vẫn cần được chấp thuận trên máy nhận.'},
 power:{icon:Power,name:'Nguồn PC',note:'Cho phép yêu cầu khóa, ngủ, khởi động lại hoặc tắt PC. Vẫn cần xác thực trên điện thoại.'},
 audio:{icon:Volume2,name:'Âm thanh PC',note:'Chạm để bật, tắt loa hoặc mic của Windows. Xem bài đang phát qua Wi-Fi nội bộ hoặc USB khi PC cho phép. Không truyền âm thanh về điện thoại.'},
 screenshot:{icon:Camera,name:'Chụp màn hình PC',note:'Chạm để lưu ảnh toàn bộ các màn hình đang mở vào thư mục Screenshots trên PC. Ảnh có thể chứa nội dung riêng tư và không được gửi về điện thoại.'},
 screen:{icon:MonitorPlay,name:'Màn hình PC',note:'Cho phép xem cả nội dung riêng tư, nhấp chuột và nhập chữ vào ứng dụng trên PC qua mạng nội bộ hoặc USB. Quyền này có hiệu lực đến khi bạn tắt. PC hiện tên điện thoại và nút Dừng trong mỗi phiên.'},
 internet:{icon:Globe2,name:'Internet',note:'Kết nối từ xa với máy đã ghép. Đăng ký đường truyền qua USB hoặc Wi-Fi.'}
}
const order=Object.keys(definitions) as AccessKey[]
export function AccessConsent({request:r}:{request:NonNullable<PC['accessRequest']>}){
 const entry=definitions[r.key]
 const [busy,wait]=useState(false)
 const answer=(accept:boolean)=>{if(!busy){wait(true);send('accessDecision',{ticket:r.ticket,accept})}}
 if(!entry)return null
 return <Sheet title="Yêu cầu cấp quyền" icon={<ShieldCheck/>} close={()=>answer(false)}>
   <Row icon={<entry.icon/>} title={entry.name} color="violet" sub={r.name+' · '+transport(r.via)} end={<ProgressLine until={r.expires}/>}/>
   <p>{entry.note}</p>
   <p>Chỉ cấp quyền nếu chính bạn vừa yêu cầu từ điện thoại này.</p>
   <div className="sheet-buttons">
    <Button disabled={busy} onClick={()=>answer(false)}>Từ chối</Button>
    <Button className="primary" disabled={busy} onClick={()=>answer(true)}>Cấp quyền</Button>
   </div>
 </Sheet>
}
export function PcAccess({phone,controls,close}:{phone:Phone;controls?:Controls;close:()=>void}){
 const access=controls?.access
 const [action,confirm]=useState<{key:AccessKey;op:'pause'|'request';revision:string}>()
 const [busy,wait]=useState<AccessKey>()
 const [error,warn]=useState('')
 const timer=useRef(0),rid=useRef('')
 const sender=senderForPc(phone.selected)
 const finish=()=>{window.clearTimeout(timer.current);rid.current='';wait(undefined)}
 useEffect(()=>()=>window.clearTimeout(timer.current),[])
 useEffect(()=>{confirm(undefined);warn('')},[access?.revision])
 usePackets(p=>{
   if(!rid.current||p.rid!==rid.current)return
   if(p.kind==='accessResult'&&(!p.host||p.host===phone.selected)){finish();confirm(undefined)}
   if(p.kind==='error'){finish();warn(p.message||'Chưa thay đổi quyền.')}
 })
 function change(key:AccessKey,op:'pause'|'resume'|'request'|'cancel'){
   if(!access||rid.current||action&&access.revision!==action.revision)return
   const id=rid.current=uid()
   wait(key);warn('')
   sender('accessChange',{rid:id,revision:access.revision,key,action:op,
    ...(key==='internet'&&op==='pause'&&phone.via==='remote'?{confirmDisconnect:true}:{})})
   timer.current=window.setTimeout(()=>{
    if(rid.current!==id)return
    finish();confirm(undefined);warn('PC chưa xác nhận. Đang đọc lại quyền.');sender('sync')
   },10000)
 }
 const asking=action?.op==='request'
 const disconnect=action?.key==='internet'&&phone.via==='remote'
 const target=phone.alias||phone.host
 return <Sheet title="Quyền trên PC" icon={<ShieldCheck/>} close={close}>
  <div className="access-target"><b>{target}</b><span>{transport(phone.via)}</span></div>
  {!access?<p>Cập nhật Umi Link trên PC để quản lý quyền tại đây.</p>:action?<div className="access-confirm">
   <h3>{asking?'Yêu cầu quyền ':disconnect?'Ngắt ':'Tạm tắt '}{definitions[action.key].name}?</h3>
   <p>{asking?definitions[action.key].note:disconnect?'Bạn sẽ mất kết nối từ xa với PC này. Để bật lại, hãy kết nối qua USB hoặc Wi-Fi nội bộ.':
     action.key==='desktopChat'?'Điện thoại chuyển sang chat cơ bản. Lịch chờ và tác vụ quản lý chat có thể dừng. Bạn có thể bật lại quyền đã cấp.':
     action.key==='terminal'?'Lệnh đang chờ hoặc đang chạy sẽ bị hủy. Bạn có thể bật lại quyền đã cấp.':
     action.key==='audio'?'Dừng điều khiển loa và mic. Giữ nguyên mức âm lượng hiện tại trên PC.':
     action.key==='screenshot'?'Tạm dừng chụp màn hình từ điện thoại này. Ảnh đã lưu trên PC vẫn được giữ nguyên.':
     action.key==='screen'?'Dừng phiên hiện tại và tạm tắt quyền xem, điều khiển màn hình PC.':
     action.key==='internet'?'Điện thoại sẽ chỉ kết nối qua USB và Wi-Fi nội bộ. Các lịch gửi từ Internet có thể dừng.':
     'Hủy yêu cầu nguồn đang chờ của điện thoại này. Bạn có thể bật lại quyền đã cấp.'}</p>
   {asking&&<p>Chờ xác nhận trên máy {target}.</p>}
   <div className="sheet-buttons">
    <Button disabled={!!busy} onClick={()=>{confirm(undefined);warn('')}}>Quay lại</Button>
    <Button className={asking?'primary':'danger'} disabled={!!busy} onClick={()=>change(action.key,action.op)}>
     {busy?<LoaderCircle className="spin"/>:null}{asking?'Gửi yêu cầu':disconnect?'Ngắt Internet':'Tạm tắt'}
    </Button>
   </div>
  </div>:<>
    <div className="permission-list">
     {order.filter(key=>key==='screenshot'||key==='screen'?typeof controls?.monitor?.[key]==='boolean':key!=='audio'||!!controls?.monitor).map(key=>{
       const def=definitions[key],active=access.enabled.includes(key),held=access.held.includes(key)
       const unavailable=key==='screen'&&!controls?.monitor?.screenLocal
       const pending=access.waiting===key,disabled=!!busy||!!access.waiting||unavailable&&!active
       const note=pending?'Chờ PC xác nhận':unavailable?'Cần cùng mạng hoặc USB':held?'Đã tạm tắt':!active?'Chưa được cấp':key==='internet'&&!access.internetOn?'Internet trên PC đang tắt':
           key==='power'&&!controls?.registered?'Cần đăng ký qua USB hoặc Wi-Fi':undefined
       return <Row key={key} icon={<def.icon/>} color={active?'green':'violet'} title={def.name} sub={note}
         end={busy===key?<LoaderCircle className="spin"/>:pending?<button className="text-link" onClick={()=>change(key,'cancel')}>Hủy yêu cầu</button>:
           active||held?<Switch label={def.name} disabled={disabled} value={active} set={value=>value?change(key,'resume'):confirm({key,op:'pause',revision:access.revision})}/>:
           <button className="request-right" disabled={disabled} aria-label={'Yêu cầu '+def.name} onClick={()=>confirm({key,op:'request',revision:access.revision})}>Yêu cầu</button>}/>
     })}
    </div>
    {access.waiting?<div className="access-wait"><span>Chờ xác nhận trên PC</span><ProgressLine until={access.expires}/></div>:
     <p className="access-help"><Check/>Bạn có thể bật lại quyền đã tạm tắt. Quyền mới cần PC xác nhận.</p>}
   </>}
   {error&&<ErrorBox text={error}/>}
 </Sheet>
}
