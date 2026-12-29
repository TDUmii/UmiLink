import {useEffect,useState,type ReactNode} from 'react'
import {ChevronDown,Gauge,Zap} from 'lucide-react'
import {clock,date,type Quota} from './link'
import {GroupTitle,Sheet} from './Shared'

function pct(n:number|null){return n==null?'—':n+'%'}
function stamp(n:number){if(!n)return 'Chưa có dữ liệu';return clock(n)+(date(n)===date(Date.now())?'':' · '+date(n))}
function until(at:number,now:number){
 const minutes=Math.ceil((at-now)/60000)
 if(minutes<=0)return 'Chờ cập nhật'
 if(minutes<60)return 'Còn '+minutes+' phút'
 const hours=Math.floor(minutes/60)
 if(hours>=24)return 'Còn '+Math.floor(hours/24)+' ngày'+(hours%24?' '+hours%24+' giờ':'')
 return 'Còn '+hours+' giờ'+(minutes%60?' '+minutes%60+'p':'')
}
function Reset({at,now,personal=false}:{at?:number;now:number;personal?:boolean}){
 if(!at||!Number.isSafeInteger(at)||at<946684800000||at>32503680000000)return <small className="reset-unknown">Chưa có giờ</small>
 const day=new Date(at).toLocaleDateString('vi-VN',{day:'2-digit',month:'2-digit'})
 return <span className={'reset-window'+(at<=now?' past':'')}>
   <time dateTime={new Date(at).toISOString()} title={stamp(at)}>{personal?'Đặt lại ':''}{clock(at)}{date(at)===date(now)?'':' · '+day}</time>
   <small>{until(at,now)}</small>
 </span>
}
function ResetTable({q,now}:{q:Quota;now:number}){
 return <div className="quota-scroll scroll" role="region" aria-label="Hạn mức từng tài khoản" tabIndex={0}>
   <table className="quota-table">
    <thead><tr><th scope="col">Tài khoản</th><th scope="col">5 giờ</th><th scope="col">Tuần</th></tr></thead>
    <tbody>{q.accounts.map(a=><tr key={a.position}>
     <th scope="row"><span>TK {String(a.position).padStart(2,'0')}</span><small title={'Cập nhật · '+stamp(a.at)}>{a.at?clock(a.at):'—'}</small></th>
     <td><b className={a.five===0?'red':''}>{pct(a.five)}</b><Reset at={a.fiveReset} now={now}/></td>
     <td><b className={a.week===0?'red':''}>{pct(a.week)}</b><Reset at={a.weekReset} now={now}/></td>
    </tr>)}</tbody>
    <tfoot><tr><th scope="row">Tổng</th><td><b>{pct(q.five)}</b></td><td><b>{pct(q.week)}</b></td></tr></tfoot>
   </table>
 </div>
}
export function QuotaBar({q,enabled=true,trigger}:{q?:Quota;enabled?:boolean;trigger?:(open:()=>void)=>ReactNode}){
 const [show,set]=useState(false)
 const [now,tick]=useState(Date.now)
 useEffect(()=>{
  if(!enabled){set(false);return}
  if(!q?.available)return
  if(!show)return
  const refresh=()=>{if(!document.hidden)tick(Date.now())}
  refresh();const interval=window.setInterval(refresh,15000)
  document.addEventListener('visibilitychange',refresh)
  return()=>{clearInterval(interval);document.removeEventListener('visibilitychange',refresh)}
 },[show,enabled,q?.available])
 if(!enabled)return null
 const rate=q?.speed??null
 if(!q?.available)return q?.message?<button className="quota-strip unavailable" title={q.message} onClick={()=>set(!show)}><Gauge/>Hạn mức · {show?q.message:'Chưa có số liệu'}</button>:null
 const five=q?.five??null,week=q?.week??null
 const personal=q.source==='personal'
 const label=personal?'Cá nhân':q.source==='all'?'Tổng tài khoản':'Tổng nhóm'
 return <>
  {trigger?trigger(()=>set(true)):<button className={'quota-strip'+(personal?' personal':'')} aria-label={personal?'Chi tiết hạn mức cá nhân':'Chi tiết hạn mức Cockpit'} onClick={()=>set(true)}>
   <span className="quota-title"><i/>{label}</span><span>5 giờ <b className={five===0?'red':''}>{pct(five)}</b></span><span>Tuần <b className={week===0?'red':''}>{pct(week)}</b></span>
   {!personal&&<span className="rate"><Zap/>{rate==null?'—':rate.toFixed(1)} <em>tok/s</em></span>}<ChevronDown/>
  </button>}
  {show&&<Sheet title={personal?'Hạn mức cá nhân':'Hạn mức Cockpit'} icon={<Gauge/>} close={()=>set(false)}>
    {personal?<><div className="quota-grid personal">
      <div><span>Còn lại · 5 giờ</span><b className="mono">{pct(five)}</b><Reset at={q.fiveReset} now={now} personal/></div>
      <div><span>Còn lại · Tuần</span><b className="mono">{pct(week)}</b><Reset at={q.weekReset} now={now} personal/></div>
    </div><p>Tài khoản đang dùng trên Codex PC · {stamp(q.updated)}</p></>:<>
    <div className="quota-grid">{[['Còn lại · 5 giờ',pct(five)],['Còn lại · Tuần',pct(week)],['Tốc độ',rate==null?'—':rate.toFixed(1)]].map(([k,v])=><div key={k}><span>{k}</span><b className="mono">{v}</b>{k==='Tốc độ'&&<small>tok/s</small>}</div>)}</div>
    <GroupTitle extra={<span className="tag">{q.loaded}/{q.members} tài khoản</span>}>Giờ hồi hạn mức</GroupTitle>
    <ResetTable q={q} now={now}/>
    <p className="fine">Giờ địa phương · Số dưới tên là giờ lấy mẫu. Tổng nhóm có thể vượt 100%.</p>
    {q.speedAt>0&&<div className="fine">Tốc độ ghi nhận lúc {stamp(q.speedAt)}</div>}
    </>}
    {q?.message&&<p>{q.message}</p>}
  </Sheet>}
 </>
}
