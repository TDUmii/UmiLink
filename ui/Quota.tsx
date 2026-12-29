import {useState} from 'react'
import {ChevronDown,Gauge,Zap} from 'lucide-react'
import {clock,date,type Quota} from './link'
import {GroupTitle,Sheet} from './Shared'

function pct(n:number|null){return n==null?'—':n+'%'}
function stamp(n:number){if(!n)return 'Chưa có dữ liệu';return clock(n)+(date(n)===date(Date.now())?'':' · '+date(n))}
export function QuotaBar({q,enabled=true}:{q?:Quota;enabled?:boolean}){
 const [show,set]=useState(false)
 if(!enabled)return null
 const rate=q?.speed??null
 if(!q?.available)return q?.message?<button className="quota-strip unavailable" title={q.message} onClick={()=>set(!show)}><Gauge/>Hạn mức · {show?q.message:'Chưa có số liệu'}</button>:null
 const five=q?.five??null,week=q?.week??null
 const personal=q.source==='personal'
 const label=personal?'Cá nhân':q.source==='all'?'Tổng tài khoản':'Tổng nhóm'
 return <>
  <button className={'quota-strip'+(personal?' personal':'')} aria-label={personal?'Chi tiết hạn mức cá nhân':'Chi tiết hạn mức Cockpit'} onClick={()=>set(true)}>
   <span className="quota-title"><i/>{label}</span><span>5 giờ <b className={five===0?'red':''}>{pct(five)}</b></span><span>Tuần <b className={week===0?'red':''}>{pct(week)}</b></span>
   {!personal&&<span className="rate"><Zap/>{rate==null?'—':rate.toFixed(1)} <em>tok/s</em></span>}<ChevronDown/>
  </button>
  {show&&<Sheet title={personal?'Hạn mức cá nhân':'Hạn mức Cockpit'} icon={<Gauge/>} close={()=>set(false)}>
    {personal?<><div className="quota-grid personal">
      <div><span>Còn lại · 5 giờ</span><b className="mono">{pct(five)}</b>{!!q.fiveReset&&<span>Đặt lại {stamp(q.fiveReset)}</span>}</div>
      <div><span>Còn lại · Tuần</span><b className="mono">{pct(week)}</b>{!!q.weekReset&&<span>Đặt lại {stamp(q.weekReset)}</span>}</div>
    </div><p>Tài khoản đang dùng trên Codex PC · {stamp(q.updated)}</p></>:<>
    <div className="quota-grid">{[['Còn lại · 5 giờ',pct(five)],['Còn lại · Tuần',pct(week)],['Tốc độ',rate==null?'—':rate.toFixed(1)]].map(([k,v])=><div key={k}><span>{k}</span><b className="mono">{v}</b>{k==='Tốc độ'&&<small>tok/s</small>}</div>)}</div>
    <p>{'Cộng phần trăm còn lại của các tài khoản trong '+(q?.source==='pool'?'nhóm đang hoạt động':'Cockpit')+'. Tổng có thể vượt 100%.'}</p>
    {q?.available&&<>
      <div className="fine">{'Tốc độ của phản hồi gần nhất có số liệu · '+stamp(q.speedAt)}</div>
      <GroupTitle extra={<span className="tag">{q.loaded}/{q.members} tài khoản</span>}>Dữ liệu trên PC</GroupTitle>
      <div className="quota-table">
       <div className="quota-head"><span>Tài khoản</span><span>5 giờ</span><span>Tuần</span><span>Cập nhật</span></div>
       {q.accounts.map(a=><div key={a.position}><span>TK {String(a.position).padStart(2,'0')}</span>
        <b className={a.five===0?'red':''}>{pct(a.five)}</b><b className={a.week===0?'red':''}>{pct(a.week)}</b><small>{stamp(a.at)}</small></div>)}
       <div className="quota-total"><strong>Tổng</strong><b>{pct(q.five)}</b><b>{pct(q.week)}</b><span/></div>
      </div>
      <p className="fine">Mỗi hàng dùng mẫu gần nhất do Cockpit lưu. Thanh trên cửa sổ có thể cập nhật khác thời điểm. Umi Link không gọi làm mới tài khoản.</p>
    </>}
    </>}
    {q?.message&&<p>{q.message}</p>}
  </Sheet>}
 </>
}
