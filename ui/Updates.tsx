import {useEffect,useState} from 'react'
import {ArrowUpCircle,CheckCircle2,ChevronRight,Download,ExternalLink,FolderOpen,LoaderCircle,RefreshCw,RotateCw,ShieldAlert,ShieldCheck} from 'lucide-react'
import {Button,Row,Sheet,Switch} from './Shared'
import {mobile,send,usePackets} from './link'

interface Update {
 phase:'idle'|'checking'|'available'|'current'|'downloading'|'verifying'|'ready'|'installing'|'saved'|'saving'|'error'
 auto:boolean;message:string;latest:string;current:string;size:number;progress:number;file?:string;checkedAt?:number;notice?:boolean;skipped?:boolean;open?:boolean;canNotify?:boolean
}
const act=(action:string,value?:boolean)=>send('update',{action,value})
export function useUpdates(){
 const [state,set]=useState<Update>({current:'1.17.0',phase:'idle',auto:false,message:'',latest:'',size:0,progress:0})
 usePackets(m=>{if(m.kind==='appUpdate')set(m as unknown as Update)})
 useEffect(()=>{act('watch')},[])
 return state
}
function hasUpdate(update:Update){return !(update.phase==='available'&&update.skipped)&&['available','downloading','verifying','ready','saved'].includes(update.phase)}
export function UpdateRow({update,open}:{update:Update;open:()=>void}){
 return <Row icon={<ArrowUpCircle/>} title="Cập nhật ứng dụng" color="violet" action={open}
  end={<span className="update-end">{hasUpdate(update)&&<b>{update.latest}</b>}<ChevronRight/></span>}/>
}
export function UpdateButton({update,open}:{update:Update;open:()=>void}){
 return <Button onClick={open}><Download/>{hasUpdate(update)?'Bản '+update.latest:'Cập nhật'}</Button>
}
const choice=(action:'later'|'skip'|'unskip',version:string)=>send('update',{action,version})
export function UpdateNotice({update:u,open}:{update:Update;open:()=>void}){
 if(u.phase!=='available'||!u.auto||u.skipped||!u.notice)return null
 if(mobile)return <div className="phone-update" role="status">
   <button onClick={open} aria-label={'Xem cập nhật Umi Link '+u.latest}><ArrowUpCircle/><span>Đã có Umi Link {u.latest}</span><ChevronRight/></button>
   <button onClick={()=>choice('later',u.latest)}>Để sau</button>
 </div>
 return <div className="update-notice" role="status">
  <ArrowUpCircle/><strong>Đã có Umi Link {u.latest}</strong>
  <button onClick={()=>choice('skip',u.latest)}>Bỏ qua bản này</button>
  <button onClick={()=>choice('later',u.latest)}>Để sau</button>
  <Button className="primary" onClick={open}>Xem cập nhật<ChevronRight/></Button>
 </div>
}
interface WaitingFor {text:string;label:string;show:()=>void}
export function UpdateSheet({update:u,close,waitingFor}:{update:Update;close:()=>void;waitingFor?:WaitingFor}){
 const {phase,latest,current,message}=u
 const busy=['checking','downloading','verifying','saving','installing'].includes(phase)
 const ready=phase==='ready'&&!mobile,saved=phase==='saved'&&mobile
 const done=ready||saved||phase==='current'
 const heading={idle:'Kiểm tra phiên bản',checking:'Đang kiểm tra…',current:'Bạn đang dùng bản mới nhất',available:u.skipped?'Đã bỏ qua bản '+latest:'Có bản mới '+latest,
  downloading:'Đang tải '+latest,verifying:'Đang xác minh tệp…',ready:'Sẵn sàng cài '+latest,installing:'Đang chuẩn bị mở lại…',
  saving:'Chọn nơi lưu tệp',saved:'Đã lưu bản '+latest,error:'Chưa thể cập nhật'}[phase]
 const size=u.size>0?(u.size/1048576).toLocaleString('vi-VN',{minimumFractionDigits:1,maximumFractionDigits:1})+' MB':''
 const icon=busy?<LoaderCircle className="spin"/>:done?<CheckCircle2/>:phase==='error'?<ShieldAlert/>:<ArrowUpCircle/>
 return <Sheet title="Cập nhật Umi Link" close={close} icon={<Download/>}>
  <div className="update-pane">
   <div className={'release-status'+(done?' done':phase==='error'?' failed':'')} role="status" aria-live="polite">
    <div>{icon}</div><section><strong>{heading}</strong><span>{mobile?'Android':'Windows x64'} · {current}{phase==='available'?' → '+latest+' · '+size:''}</span></section>
   </div>
   {phase==='downloading'&&<div className="release-progress"><progress max={100} value={u.progress}/><b>{u.progress}%</b></div>}
   {ready&&waitingFor?<p className="update-problem" role="status">{waitingFor.text}</p>:message&&<p className="update-problem">{message}</p>}
   {saved?<p>Mở <strong>{u.file||'tệp APK'}</strong> trong Tải xuống và chọn <b>Cập nhật</b> khi Android hỏi.</p>:
    ready&&waitingFor?null:ready?<p>Umi Link sẽ mở lại, sau đó kết nối lại với điện thoại. Các thiết bị đã ghép vẫn được giữ.</p>:
    phase==='current'&&u.checkedAt?<p>Đã kiểm tra lúc {new Date(u.checkedAt).toLocaleTimeString('vi-VN',{hour:'2-digit',minute:'2-digit'})}.</p>:null}
   <div className="update-cta">
    {busy?<Button className="full" disabled><LoaderCircle className="spin"/>{phase==='downloading'?'Đang tải…':'Vui lòng đợi…'}</Button>:
     saved?<Button className="primary full" onClick={()=>act('downloads')}><FolderOpen/>Mở Tải xuống</Button>:
     ready&&waitingFor?<Button className="primary full" onClick={()=>{close();waitingFor.show()}}>{waitingFor.label}<ChevronRight/></Button>:
     ready?<Button className="primary full" onClick={()=>act('apply')}><RotateCw/>Cài và mở lại</Button>:
     phase==='available'?<Button className="primary full" onClick={()=>act('download')}><Download/>{mobile?'Tải APK đã ký':'Tải bản cập nhật'}</Button>:
     <Button className={phase==='current'?'full':'primary full'} onClick={()=>act('check')}><RefreshCw/>{phase==='current'||phase==='error'?'Kiểm tra lại':'Kiểm tra bản mới'}</Button>}
   </div>
   {phase==='available'&&<div className="update-choice">
    <button onClick={()=>choice(u.skipped?'unskip':'skip',latest)}>{u.skipped?'Nhận lại thông báo':'Bỏ qua bản '+latest}</button>
    {!u.skipped&&<button onClick={()=>{choice('later',latest);close()}}>Để sau</button>}
    <button onClick={()=>act('check')}>Kiểm tra lại</button>
   </div>}
   <div className="update-verification"><ShieldCheck/><span>{done?'Đã kiểm tra chữ ký bản phát hành':'Xác minh chữ ký trước khi cài'}</span></div>
   <Row icon={<RefreshCw/>} title="Tự kiểm tra bản mới" sub="Khi mở lại ứng dụng và mỗi 2 giờ. Chỉ tải khi bạn chọn." end={<Switch label="Tự kiểm tra bản mới" value={u.auto} set={v=>act('auto',v)}/>}/>
   {mobile&&u.auto&&u.canNotify===false&&<Row icon={<ArrowUpCircle/>} title="Cho phép thông báo bản mới" sub="Hiện thông báo khi đang dùng ứng dụng khác" action={()=>send('alertPermission')}/>}
   <Row icon={<ExternalLink/>} title="Xem trên GitHub" action={()=>act('open')}/>
   {saved&&<Button className="ghost full" onClick={()=>act('check')}>Kiểm tra lại</Button>}
  </div>
 </Sheet>
}
