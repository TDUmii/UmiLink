import {useEffect,useRef,useState} from 'react'
import {CheckCircle2,HardDrive,LoaderCircle,Monitor,RefreshCw,Trash2} from 'lucide-react'
import {Button,IconButton,Sheet} from './Shared'
import {send,usePackets} from './link'

interface Report {bytes:number;total:number;limit:number;manual:boolean;cleaned:number;partial:boolean}
function size(bytes:number){
 if(bytes<=0)return '0 B'
 if(bytes<1024)return bytes+' B'
 const unit=bytes>=1073741824?3:bytes>=1048576?2:1
 return (bytes/1024**unit).toLocaleString('vi-VN',{maximumFractionDigits:1})+' '+['B','KB','MB','GB'][unit]
}
export function StoragePanel({close}:{close:()=>void}){
 const [report,setReport]=useState<Report>()
 const [busy,setBusy]=useState<'status'|'clean'|''>('status')
 const [error,setError]=useState('')
 const timer=useRef(0)
 function request(action:'status'|'clean'){
  clearTimeout(timer.current);setBusy(action);setError('')
  timer.current=window.setTimeout(()=>{setError('Chưa nhận được số đo. Hãy thử lại.');setBusy('')},15000)
  send('storage',{action})
 }
 usePackets(p=>{
  if(p.kind!=='storage')return
  if(busy==='clean'&&!p.manual&&!p.error)return
  clearTimeout(timer.current);setBusy('')
  if(p.error){setError(p.error);return}
  setError('');setReport(p as unknown as Report)
 })
 useEffect(()=>{request('status');return()=>clearTimeout(timer.current)},[])
 return <Sheet title="Bộ nhớ tạm" close={close} icon={<HardDrive/>}>
  <div className="storage-panel">
   <div className="cache-meter">
    <div className="across"><span>Tệp tạm trên điện thoại</span><IconButton label="Đo lại dung lượng" disabled={!!busy} onClick={()=>request('status')}><RefreshCw className={busy==='status'?'spin':''}/></IconButton></div>
    <strong>{report?size(report.bytes):'—'}</strong>
    {report&&<><progress aria-label="Dung lượng tạm so với ngưỡng tự dọn" value={Math.min(report.bytes,report.limit)} max={report.limit}/>
     <div className="across"><span>Ngưỡng tự dọn</span><b>{size(report.limit)}</b></div></>}
   </div>
   {report&&report.total>=0&&<div className="across storage-total"><span>Tổng dung lượng ứng dụng</span><b>{size(report.total)}</b></div>}
   <div className="storage-explain"><Monitor/><span>Lịch sử chat nằm trên PC. Dọn tệp tạm vẫn giữ bản nháp, cài đặt và máy đã ghép.</span></div>
   <div role="status" className="storage-result">
    {error?<span className="red">{error}</span>:busy?(busy==='clean'?'Đang dọn…':'Đang đo dung lượng…'):
     report?.partial?'Một số tệp đang được sử dụng.':report?.manual?<><CheckCircle2/>{report.cleaned>0?'Đã giải phóng '+size(report.cleaned):report.bytes===0?'Không còn tệp tạm.':'Đã yêu cầu dọn. Một số tệp có thể được tạo lại.'}</>:null}
   </div>
   {error?<Button className="full" onClick={()=>request('status')}><RefreshCw/>Đo lại</Button>:
    <Button className="primary full" disabled={!!busy||!report} onClick={()=>request('clean')}>{busy==='clean'?<LoaderCircle className="spin"/>:<Trash2/>}Dọn bộ nhớ tạm</Button>}
  </div>
 </Sheet>
}
