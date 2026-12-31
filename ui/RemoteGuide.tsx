import {useEffect,useState} from 'react'
import {ArrowRight,Check,ChevronRight,Cloud,Globe2,KeyRound,LoaderCircle,MonitorSmartphone,Settings2,Smartphone,Wifi} from 'lucide-react'
import {Button,Sheet} from './Shared'
import {send,transport,type PC} from './link'

type Props={pc:PC;pair:()=>void;close:()=>void;advanced:()=>void;initial:string}
function RouteStep({done,active,title,detail,icon:Icon,spinning=false}:{done:boolean;active:boolean;title:string;detail?:string;icon:typeof Wifi;spinning?:boolean}){
 return <li className={done?'checked':active?'current':''} aria-current={active&&!done?'step':undefined}>
   <span>{done?<Check/>:spinning?<LoaderCircle className="spin"/>:<Icon/>}</span>
   <div><b>{title}</b>{detail&&<p>{detail}</p>}</div>
 </li>
}

export function RemoteGuide({pc,pair,close,advanced,initial}:Props){
 const r=pc.remote!,gateway=r.tunnel
 const [selection,pick]=useState(initial)
 const [working,wait]=useState(false)
 const [delayed,notify]=useState(false)
 const local=pc.network.links.filter(l=>l.via==='wifi'||l.via==='usb')
 // Do not silently switch a pending grant to whichever phone comes online next.
 const target=pc.paired.find(d=>d.kid===selection)
 const connection=pc.network.links.find(l=>l.kid===target?.kid)
 const nearby=!!connection&&connection.via!=='remote'
 const current=!!target&&!!target.internet&&r.internet
 const held=target?.held?.includes('internet')
 const registered=current&&!!target?.provisioned
 const through=registered&&connection?.via==='remote'
 const usable=registered&&!pc.paused&&(gateway?.phase==='ready'||through)
 const checking=registered&&!usable&&!pc.paused
 const others=pc.paired.filter(d=>!r.internet&&d.kid!==selection&&d.internet)
 const oldClient=nearby&&connection?.boundInternet===false
 const canStart=!!target&&nearby&&!held&&!oldClient&&!pc.paused&&!current
 const phase=gateway?.phase
 useEffect(()=>{if(current||!target||!nearby)wait(false)},[current,selection,nearby,!!target])
 useEffect(()=>{
   if(!working)return
   const t=window.setTimeout(()=>{wait(false);notify(true)},8500)
   return()=>window.clearTimeout(t)
 },[working])
 const enable=()=>{
   if(!canStart||working)return
   notify(false);wait(true);send('setupInternet',{kid:selection,alsoOnline:others.map(d=>d.kid)})
 }
 const localStep=registered||!!target&&nearby
 const first=pc.paused?'Kết nối đang tạm dừng.':!pc.paired.length?'Ghép bằng mã hoặc QR qua Wi-Fi. Bạn cũng có thể dùng cáp USB.':
   !target?'Chọn một điện thoại đã ghép.':!localStep?'Mở Umi Link trên điện thoại, chọn PC này qua USB hoặc Wi-Fi.':undefined
 const provision=oldClient?'Cập nhật Umi Link trên điện thoại trước.':held?'Mở Quyền trên PC ở điện thoại và bật lại Internet.':
   !target?undefined:!current?'Chỉ cấp Internet cho điện thoại bạn nhận ra.':
   !registered?(nearby?'Giữ điện thoại kết nối để lưu khóa.':'Kết nối lại bằng USB hoặc Wi-Fi để nhận khóa.'):undefined
 const problem=gateway?.problem
 const phaseText=phase==='download'?'Đang tải và kiểm tra Cloudflare Tunnel…':
   phase==='checking'?problem||(r.fixedHost?'Đang kiểm tra tên miền riêng…':'Đang kiểm tra địa chỉ mới. DNS có thể cần vài phút.'):
   phase==='retry'?problem||'Đang thử lại. Kiểm tra kết nối Internet của PC.':'Đang mở đường hầm…'
 const routeHint=through?'Điện thoại này đang sử dụng Internet.':usable?'Trên điện thoại, mở Kết nối → Internet để thử ngay, kể cả khi đang ở nhà.':
   checking?phaseText:!current?(r.fixedHost?'Giữ nguyên tên miền riêng của máy.':'Umi Link tự mở đường hầm khi chạy. Không cần mở cổng trên router.'):undefined
 return <Sheet title="Dùng Internet" close={close} icon={<Globe2/>}>
  <div className="remote-guide">
   {pc.paired.length>0&&<div className="route-choice" role="group" aria-label="Điện thoại dùng từ xa">
    {pc.paired.map(d=>{
     const l=pc.network.links.find(x=>x.kid===d.kid)
     return <button key={d.kid} type="button" disabled={working} aria-pressed={selection===d.kid}
       onClick={()=>{pick(d.kid);notify(false)}}>
      <Smartphone/><span><b>{d.name}</b><small>{l?transport(l.via):'Chưa kết nối'}</small></span>{selection===d.kid&&<Check/>}</button>
    })}
   </div>}
   <ol aria-live="polite">
    <RouteStep done={localStep&&!pc.paused} active={!localStep||pc.paused} title={localStep?'Điện thoại đã ghép':'Kết nối tại chỗ'} detail={first} icon={MonitorSmartphone}/>
    <RouteStep done={registered} active={localStep&&!registered} title={registered?'Đã lưu khóa trên điện thoại':'Đăng ký Internet'} detail={provision} icon={KeyRound} spinning={current&&!registered&&nearby&&!oldClient}/>
    <RouteStep done={usable} active={checking} title={usable?'Đường truyền đã xác minh':r.fixedHost?'Kiểm tra tên miền':'Đường hầm bảo mật'} detail={routeHint} icon={Cloud} spinning={checking}/>
   </ol>
   {!!target&&!current&&!r.fixedHost&&<div className="route-privacy">{r.locate?'Cloudflare cấp địa chỉ tạm. Điện thoại tự tìm lại qua địa chỉ mã hóa trên ntfy.sh.':'Địa chỉ tạm có thể thay đổi. Tự tìm địa chỉ mới đang tắt.'} Thoát hẳn Umi Link sẽ ngắt đường hầm.</div>}
   {registered&&!r.fixedHost&&r.locate&&gateway?.directory==='error'&&<p className="route-alert">Chưa đồng bộ được địa chỉ mới. Mở Tùy chọn Internet để sao chép thủ công.</p>}
   {registered&&!r.fixedHost&&r.locate&&gateway?.directory==='synced'&&<div className="route-synced"><Check/>Đã đồng bộ địa chỉ mã hóa</div>}
   {canStart&&others.length>0&&<p className="route-alert">Khi bật lại, các máy đã có quyền cũng được truy cập gồm {others.map(t=>t.name).join(', ')}.</p>}
   {delayed&&!current&&<p className="route-alert">Chưa nhận được xác nhận. Kiểm tra điện thoại và thử lại.</p>}
   {pc.paused?<Button className="full primary" onClick={()=>send('setting',{key:'paused',value:false})}>Tiếp tục kết nối</Button>:
    canStart?<Button className="primary full" disabled={working} onClick={enable}>{working?<LoaderCircle className="spin"/>:<Globe2/>}Bật Internet cho máy này</Button>:
    !pc.paired.length?<Button className="primary full" onClick={pair}><Smartphone/>Ghép điện thoại<ArrowRight/></Button>:
    !target&&local.length===1?<Button className="full" onClick={()=>pick(local[0].kid)}>Chọn máy đang kết nối</Button>:null}
   <div className="guide-links">
    {!!pc.paired.length&&<button className="text-link" onClick={pair} disabled={working}>Ghép máy khác<ChevronRight/></button>}
    <button className="text-link" onClick={advanced} disabled={working}><Settings2/>Tùy chọn Internet</button>
   </div>
  </div>
 </Sheet>
}
