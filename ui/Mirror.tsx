import {useState} from 'react'
import {CastViewer} from './Cast'
import {ArrowRight,Cable,Check,CircleHelp,Eye,Home,KeyRound,Keyboard,Layers2,LoaderCircle,MonitorSmartphone,MousePointer2,Play,Power,ShieldCheck,Smartphone,Square,Usb,Volume2,Volume1,Wifi} from 'lucide-react'
import {send,type PC} from './link'
import {Button,Dot,ErrorBox,GroupTitle,PageHeader,Row,Sheet,Switch} from './Shared'

const command=(action:string,params:Record<string,unknown>={})=>send('mirror',{action,...params})
export function MirrorPage({pc,usb,guide}:{pc:PC;usb:()=>void;guide:()=>void}){
 const m=pc.mirror
 const [method,select]=useState(pc.device.status==='ready'||m.state==='running'?m.via:'link')
 const [kid,target]=useState('')
 const peer=pc.network.links.find(x=>x.kid===kid)||pc.network.links[0]
 const direct=method==='link'
 const cast=pc.cast.state!=='idle'
 const [profile,setProfile]=useState(m.quality)
 const [readOnly,lock]=useState(m.readOnly)
 const [address,setAddress]=useState('')
 const [pairIp,setPair]=useState('')
 const [pin,setPin]=useState('')
 const [show,modal]=useState(false)
 const running=m.state==='running'
 const busy=!['idle','error','running'].includes(m.state)
 const mode=running?m.via:method
 const viaUsb=mode==='usb'
 const available=direct?!!peer:viaUsb?pc.device.status==='ready':!!m.wifi
 const start=()=>direct?send('castStart',{kid:peer?.kid,control:!readOnly,quality:profile}):command('start',{via:method,quality:profile,readOnly})
 const labels:Record<string,string>={starting:'Đang mở màn hình…',downloading:'Đang tải scrcpy…',connecting:'Đang kết nối…',pairing:'Đang ghép…'}
 return <>
  <PageHeader title="Điện thoại">
   <Button className="thin" onClick={guide}><CircleHelp/>Hướng dẫn</Button>
  </PageHeader>
  {cast?<CastViewer pc={pc}/>:<div className="mirror-intro">
   <div className="mirror-symbol"><MonitorSmartphone/></div><div className="grow"><h2>{direct?peer?.name||'Chưa kết nối Umi Link':viaUsb?pc.device.name||'Điện thoại Android':m.wifi||'Android không dây'}</h2>
   <div className="flex gap"><Dot on={running||available}/>{running?(m.readOnly?'Đang xem màn hình':'Đang điều khiển'):available?'Sẵn sàng kết nối':direct?'Mở Umi Link trên điện thoại':viaUsb?'Chưa nhận cáp USB':'Cần ghép gỡ lỗi không dây'}</div>
   </div>
   {running?<Button className="danger" onClick={()=>command('stop')}><Square/>Dừng chiếu</Button>:
    <Button className="primary" disabled={busy||!available} onClick={start}>{busy?<LoaderCircle className="spin"/>:<Play/>}{busy?labels[m.state]:direct?'Yêu cầu chiếu':m.installed?'Mở màn hình':'Tải và mở scrcpy'}</Button>}
  </div>}
  {!cast&&pc.cast.message&&<div className="cast-message">{pc.cast.message}</div>}
  {m.problem&&<ErrorBox text={m.problem}/>}
  {running&&!m.readOnly&&<div className="mirror-keys">{([['back','Quay lại',ArrowRight],['home','Màn hình chính',Home],['recents','Đa nhiệm',Layers2],['volumeDown','Giảm âm',Volume1],['volumeUp','Tăng âm',Volume2],['wake','Đánh thức',Power]] as const).map(([key,title,Icon])=>
    <button key={key} onClick={()=>command('key',{key})}><Icon/>{title}</button>)}</div>}
  {!cast&&<div className="home-grid">
    <div className="stack"><div className="panel mirror-options"><GroupTitle>Đường truyền</GroupTitle>
     <div className="segments mirror-modes"><button disabled={busy||running} aria-pressed={viaUsb} onClick={()=>select('usb')}><Usb/>USB</button><button disabled={busy||running} aria-pressed={direct} onClick={()=>select('link')}>Umi Link</button><button disabled={busy||running} aria-pressed={method==='wifi'} onClick={()=>select('wifi')}>ADB Wi-Fi</button></div>
     {direct?<><Row icon={<Wifi/>} color="blue" title="Qua kết nối đã ghép" sub={peer?.via==='remote'?'Qua Internet · Cần xác nhận chiếu':undefined}/>
      {pc.network.links.length>1&&<select aria-label="Chọn điện thoại" className="field" value={peer?.kid} onChange={e=>target(e.target.value)}>{pc.network.links.map(l=><option key={l.kid} value={l.kid}>{l.name} · {l.via}</option>)}</select>}</>:viaUsb?<Row icon={<Cable/>} color="violet" title="Cáp dữ liệu" sub={available?'Đã cấp quyền ADB trên điện thoại.':'Kiểm tra gỡ lỗi USB.'} action={usb}/>:
      <><Row icon={<Wifi/>} color="blue" title="Gỡ lỗi không dây" sub={m.wifi?'Đã nối với '+m.wifi:'Android 11 trở lên · Ghép bằng mã Android'} action={running?undefined:()=>modal(true)}/>
      {m.wifi&&!running&&<Button className="thin" onClick={()=>command('disconnect')}>Ngắt ADB Wi-Fi</Button>}</>}
     <Row icon={<Eye/>} title="Chỉ xem" end={<Switch label="Chỉ xem điện thoại" disabled={running||busy} value={running?m.readOnly:readOnly} set={lock}/>}/>
    </div>
    <div className="panel"><GroupTitle>Chất lượng hình</GroupTitle>
     {([['eco','Tiết kiệm','1024 px · 30 FPS · 3 Mbps'],['balance','Cân bằng','1600 px · 60 FPS · 8 Mbps'],['sharp','Nét cao','2460 px · 60 FPS · 16 Mbps']] as const).map(([id,title,sub])=>
      <button className={'quality-row '+((running?m.quality:profile)===id?'chosen':'')} key={id} disabled={busy||running} onClick={()=>setProfile(id)}>
       <span><strong>{title}</strong><small>{direct?({eco:'960 px · 25 FPS · 2,2 Mbps',balance:'1440 px · 40 FPS · 5,5 Mbps',sharp:'1920 px · 50 FPS · 9,5 Mbps'})[id]:sub}</small></span><div>{(running?m.quality:profile)===id&&<Check/>}</div></button>)}
    </div></div>
    {direct?<div className="stack"><div className="panel mirror-guide"><GroupTitle>Chiếu qua Umi Link</GroupTitle>
      <Row icon={<MonitorSmartphone/>} title="Mở Umi Link trên điện thoại" sub="Xác nhận yêu cầu chiếu trên điện thoại."/>
      <Row icon={<ShieldCheck/>} color="green" title="Chạm và vuốt theo từng phiên" sub="Bật Umi Link trong Trợ năng của Android."/>
      <Row icon={<Keyboard/>} title="Nhập bằng bàn phím PC" sub="Dùng chế độ USB hoặc ADB Wi-Fi để có đầy đủ bàn phím của scrcpy."/>
    </div></div>:<div className="stack"><div className="panel mirror-guide"><GroupTitle>Thao tác trong cửa sổ Android</GroupTitle>
     <Row icon={<MousePointer2/>} color="violet" title="Bấm và vuốt" sub="Bấm chuột trái để chạm. Giữ và kéo để vuốt, lăn chuột để cuộn."/>
     <Row icon={<Keyboard/>} color="blue" title="Bàn phím" sub="Bấm ô nhập trên điện thoại rồi gõ. Dùng Alt + V để chủ động dán văn bản từ PC."/>
     <Row icon={<Smartphone/>} color="green" title="Phím Android" sub="Chuột phải để quay lại, chuột giữa về màn hình chính. Alt + F bật toàn màn hình."/>
    </div>
    <div className="panel safety-note"><div className="row-icon green"><ShieldCheck/></div><div><strong>scrcpy {m.version} · H.264</strong><p>Chỉ mở khi bạn yêu cầu. Tắt âm thanh và tự đồng bộ clipboard. Đóng cửa sổ để ngừng chiếu.</p><p>Các thông số là giới hạn đặt trước. Tốc độ thực tế tùy điện thoại và mạng.</p></div></div></div>
    }
  </div>}
  {show&&<Sheet title="ADB qua Wi-Fi" icon={<Wifi/>} close={()=>{modal(false);setPin('')}}>
   <p>Trong <b>Tùy chọn nhà phát triển</b> của Android, mở <b>Gỡ lỗi không dây</b>. Chỉ dùng trên mạng bạn tin cậy.</p>
   <h3>1. Ghép bằng mã Android</h3>
   <p>Chọn “Ghép nối thiết bị bằng mã ghép nối”. Nhập địa chỉ kèm cổng và mã 6 chữ số đang hiện.</p>
   <div className="address-row"><input className="field mono" value={pairIp} onChange={e=>setPair(e.target.value)} placeholder="192.168.0.11:37001"/><input type="password" autoComplete="off" className="field mono" inputMode="numeric" maxLength={6} value={pin} onChange={e=>setPin(e.target.value.replace(/\D/g,''))} placeholder="Mã ghép"/></div>
   <Button className="thin" disabled={busy||!pairIp||pin.length!==6} onClick={()=>{command('pair',{address:pairIp,code:pin});setPin('')}}><KeyRound/>Ghép đôi</Button>
   <h3 className="next-step">2. Kết nối với điện thoại</h3>
   <p>Trở lại màn hình Gỡ lỗi không dây. Dùng <b>địa chỉ IP và cổng</b> trên màn hình chính, khác với cổng ghép ở trên.</p>
   <input className="field mono" value={address} onChange={e=>setAddress(e.target.value)} placeholder="IPv4:cổng kết nối"/>
   {!!m.problem&&<ErrorBox text={m.problem}/>}
   <div className="sheet-buttons"><Button onClick={()=>{modal(false);setPin('')}}>Đóng</Button><Button className="primary" disabled={busy||!address} onClick={()=>command('connect',{address})}>{busy?<LoaderCircle className="spin"/>:<Wifi/>}{m.wifi?'Đã kết nối':'Kết nối'}</Button></div>
  </Sheet>}
 </>
}
