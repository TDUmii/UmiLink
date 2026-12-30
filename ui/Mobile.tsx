import {useEffect,useMemo,useState,type ReactNode} from 'react'
import {HostPicker,PcPicker,changePc} from './HostPicker'
import {MonitorMenu,MonitorPage} from './Monitor'
import {MonitorSettings} from './MusicCard'
import {readBoard,saveBoard,type Board} from './deskGrid'
import {ArrowLeftRight,MonitorDot,MonitorPlay} from 'lucide-react'
import {ScreenPage} from './Screen'
import './host-picker.css'
import {ArrowRight,Check,ChevronRight,ChevronLeft,CircleHelp,Info,Link2,LoaderCircle,MessagesSquare,Monitor,MonitorSmartphone,Moon,Network,Radio,RefreshCw,Settings2,ShieldCheck,Smartphone,Sun,HardDrive,Unlink,Usb,Wifi} from 'lucide-react'
import {DevicePanel,useDeviceStatus} from './DeviceAccess'
import {PcAccess} from './PcAccess'
import {PhoneInvite} from './Pairing'
import {StoragePanel} from './StoragePanel'
import {DataAllowance,DataUsageSheet,UsageBanner,usageText,type Usage} from './DataUsage'
import {Signal} from 'lucide-react'
import {MediaSettings} from './Media'
import {Images,SquareTerminal} from 'lucide-react'
import {TerminalSheet} from './Terminal'
import {forgetPhoneData} from './drafts'
import {BellRing,Globe2,Power,QrCode} from 'lucide-react'
import {PowerMenu,PowerPanel,PowerBanner} from './Computer'
import {useYogaBook} from './YogaBook'
import type {Controls,Quota} from './link'
import {Landscape} from './Artwork'
import {UpdateRow,UpdateSheet,useUpdates} from './Updates'
import {Brand,Button,Code,CopyLine,Dot,ErrorBox,GroupTitle,IconButton,Latency,PageHeader,Row,Sheet,Switch} from './Shared'
import {send,transport,type Phone,type State,type Found,type Page,type Alerts,usePackets} from './link'

interface Props {quota?:Quota;shareQuota:boolean;phone:Phone;controls?:Controls;state:State;page:Page;go:(page:Page)=>void;light:boolean;theme:()=>void;children:ReactNode;inChat:boolean;back:()=>void;alerts:Alerts}
const tabs=[['chats','Hội thoại',MessagesSquare],['monitor','Theo dõi',MonitorDot],['home','Kết nối',Link2],['settings','Cài đặt',Settings2]] as const
export function Mobile({phone:p,quota,shareQuota,controls,state,page,go,light,theme,children,inChat,back,alerts}:Props){
 const [sheet,show]=useState('')
 const [immersive,expand]=useState(false)
 const [editing,arrange]=useState(false)
 const [boardVersion,reloadBoard]=useState(0)
 const board=useMemo(()=>readBoard(p.selected||''),[p.selected,boardVersion])
 const save=(b:Board)=>{
   if(!p.selected||!saveBoard(p.selected,b))return false
   reloadBoard(n=>n+1);return true
 }
 useEffect(()=>{if(page!=='monitor'||p.status!=='online')arrange(false)},[page,p.status,p.selected])
 const [origin,returnTo]=useState<Page>('home')
 const openScreen=()=>{returnTo(page);go('screen')}
 useEffect(()=>{if(page!=='monitor'||p.status!=='online')expand(false)},[page,p.status,p.selected])
 const [usage,setUsage]=useState<Usage>()
 useEffect(()=>send("dataUsage"),[])
 const device=useDeviceStatus()
 const update=useUpdates()
 const [address,setAddress]=useState('')
 const [forget,setForget]=useState('')
 const [refreshing,setRefreshing]=useState(false)
 const active=p.status==='online'
 const yoga=useYogaBook(p.selected,controls,active&&(page==='home'||sheet==='power'))
 const busy=['reconnecting','connecting'].includes(p.status)
 const verify=p.status==='pairing'
 const method=p.mode
 const held=!!usage?.paused&&busy&&method!=='usb'
 const local=p.stats
 const close=()=>show('')
 const scan=()=>{send('scan');setRefreshing(true);setTimeout(()=>setRefreshing(false),1600)}
 const skip=()=>send('disconnect')
 const switcher=()=>show('pcs')
 const addPc=()=>{
   if(!window.dispatchEvent(new Event('umi-before-switch',{cancelable:true})))return
   close();go('home');skip()
 }
 const pickPcButton=(scan:boolean)=><button className={'pick-pc'+(scan?' scan-pcs':'')} onClick={switcher}>
  <ArrowLeftRight/>{scan?'Chọn máy tính':'Đổi PC'}</button>
 usePackets(m=>{
  if(m.kind==='dataUsage')setUsage(m as unknown as Usage)
  if(m.kind==='mobile'&&(m.status!=='online'||m.selected!==p.selected)){
   arrange(false)
   if(['power','terminal','access','desk'].includes(sheet))close()
  }
  if(m.kind==='controls'&&m.pending&&sheet==='power')close()
  if(m.kind!=='back')return
  if(document.querySelector('.scrim')){
   const scrim=Array.from(document.querySelectorAll<HTMLElement>('.scrim')).at(-1)
   if(scrim?.querySelector('.compact-control'))scrim.click()
   else scrim?.querySelector<HTMLButtonElement>('.sheet-head button')?.click()
  }else if(page==='screen'&&active)return
  else if(editing&&page==='monitor')arrange(false)
  else if(immersive&&page==='monitor')expand(false)
  else if(document.querySelector('.end-selection'))document.querySelector<HTMLButtonElement>('.end-selection')?.click()
  else if(verify||p.manual)skip()
  else if(active&&page==='chats'&&!inChat)back()
  else if(active&&page==='chats'&&document.querySelector('.phone-find'))document.querySelector<HTMLButtonElement>('.phone-find .close-find')?.click()
  else if(active&&page!=='chats')go('chats')
  else if(!active&&page!=='home')go('home')
  else send('back')
 })
 const scanned=new Map<string,Found[]>()
 for(const entry of p.hosts){const list=scanned.get(entry.id)||[];list.push(entry);scanned.set(entry.id,list)}
 const internet=()=>{setAddress('');show('internet')}
 const modes=<div className="segments routes" aria-label="Đường truyền ưu tiên">
  {([['auto','Tự động',Radio],['usb','USB',Usb],['wifi','Wi-Fi',Wifi],['remote','Internet',Globe2]] as const).map(([value,label,Icon])=>
   <button key={value} type="button" aria-pressed={method===value} onClick={()=>{if(value==='remote'&&!p.remoteAvailable)internet();else send('mode',{value})}}><Icon/>{label}</button>)}
 </div>
 const top=<div className="mobile-top"><Brand/><IconButton label="Hướng dẫn" onClick={()=>show('help')}><CircleHelp/></IconButton></div>
 const scanpage=<>
   {top}
   <div className="phone-hero"><Landscape small/><div className="dots"/><span className="halo"/></div>
   <div className="phone-intro"><h1>{held?'Đã tạm dừng':busy?(p.status==='reconnecting'?'Đang kết nối lại':'Đang kết nối'):'Kết nối với PC'}</h1>
   {!busy&&<p>Ghép lần đầu qua USB hoặc Wi-Fi.</p>}</div>
   {modes}
   {!p.manual&&p.saved.length>0&&pickPcButton(true)}
   {!p.manual&&!busy&&<Button className="primary full invite-btn" onClick={()=>send('invitation')}><QrCode/>Mã ghép và QR</Button>}
   {p.error&&<ErrorBox text={p.error} action={scan}/>}
   {held?<div className="panel joining"><Row icon={<Signal/>} color="violet" title={p.alias||p.host||'PC'} sub="Dùng USB hoặc Wi-Fi không tính phí" end={<Button className="thin" onClick={()=>show('usage')}>Ngân sách</Button>}/></div>:
   busy?<div className="panel joining"><Row icon={<LoaderCircle className="spin"/>} color="violet" title={p.host||'PC'} sub={p.remoteHint||((method==='remote'||p.via==='remote')?'Qua Internet':method==='auto'?'USB · Wi-Fi'+(p.remoteAvailable?' · Internet':''):transport(method))} end={<Button className="thin" onClick={skip}>Hủy</Button>}/></div>:
    <><GroupTitle extra={<IconButton label="Quét lại" onClick={scan}><RefreshCw className={refreshing?'spin':''}/></IconButton>}>Máy tính gần đây</GroupTitle>
     <div className="panel found">
     {scanned.size>0?Array.from(scanned).map(([id,items])=>{
       const h=items[0],wifi=items.find(e=>e.via==='wifi'),usb=items.some(e=>e.via==='usb')
       const usable=method==='auto'||items.some(e=>e.via===method)
       return <button type="button" className="found-row" key={id} onClick={()=>changePc(id,usable?method:'auto')}>
        <div className="pc-icon"><Monitor/><Dot on/></div>
        <div className="grow"><strong>{h.name}</strong><div className="found-info">{usb&&<span><Usb/>USB</span>}{wifi&&<span><Wifi/>{wifi.ip}</span>}</div>
         {!usable&&<small>Chạm để dùng Tự động</small>}
        </div><div className="pair-arrow"><ChevronRight/></div>
       </button>
     }):<Row icon={<Radio className="breathe"/>} title="Đang tìm máy tính…" sub={method==='usb'?'Kiểm tra cáp và gỡ lỗi USB':'Mở Umi Link trên PC để tìm máy'} color="violet"/>}
     </div>
     {p.saved.filter(d=>!scanned.has(d.id)).length>0&&<><GroupTitle>Đã ghép</GroupTitle><div className="panel">
      {p.saved.filter(d=>!scanned.has(d.id)).map(d=><Row key={d.id} title={d.alias||d.name} icon={<Monitor/>} sub={d.available?'Internet':undefined} action={()=>changePc(d.id,method==='remote'&&!d.available?'auto':method==='auto'?d.mode||'auto':method)}/>)}
     </div></>}
    </>}
   {busy&&!held&&p.remoteHint&&<button type="button" className="text-link manual retry-remote" disabled={refreshing} onClick={scan}><RefreshCw className={refreshing?'spin':''}/>Thử lại ngay</button>}
   {p.remoteEnabled&&<button className="text-link manual" onClick={internet}><Globe2/>Địa chỉ Internet</button>}
   {!held&&method!=='remote'&&<button className="text-link manual" onClick={()=>send('manual')}><Network/>Kết nối bằng IP</button>}
  </>
 const pairing=<div className="verify-phone">
    <IconButton label="Hủy" onClick={skip}><ChevronLeft/></IconButton><div className="verification-symbol"><ShieldCheck/></div>
    <div className="phone-intro"><h1>Kiểm tra mã ghép đôi</h1><p>So sánh mã này với mã trong cửa sổ Umi Link trên <b>{p.host}</b>.</p></div>
    <Code value={p.code}/>
    <div className="pair-check"><div className={p.confirmed?'ok':''}>{p.confirmed?<Check/>:<Smartphone/>}{p.confirmed?'Đã xác nhận trên điện thoại':'Chờ bạn xác nhận trên điện thoại'}</div>
     <div className={p.pcConfirmed?'ok':''}>{p.pcConfirmed?<Check/>:<Monitor/>}{p.pcConfirmed?'PC đã cho phép':'Chờ xác nhận trên PC'}</div></div>
    <div className="verify-actions">{!p.confirmed&&<Button className="primary" onClick={()=>send('match',{code:p.code})}><Check/>Hai mã trùng nhau</Button>}
      <Button className="ghost" onClick={skip}>Hủy kết nối</Button></div>
 </div>
 const online=<>
  <PageHeader title="Kết nối">{pickPcButton(false)}</PageHeader>
  <div className="connected-hero"><Landscape connected small/><div className="connected-host"><h2>{p.alias||p.host}</h2><span>{p.name}<ArrowRight size={13}/>{transport(p.via)}</span></div></div>
  <GroupTitle>Đường truyền</GroupTitle>{modes}
  {sheet!=='power'&&yoga}
  <div className="panel phone-controls">
   {typeof controls?.monitor?.screen==='boolean'&&<Row title="Màn hình PC" icon={<MonitorPlay/>} color="green" end={<span className="remote-link-state">{!controls.monitor.screenLocal?'Cần Wi-Fi hoặc USB':controls.monitor.screen?'Xem và điều khiển':'Cần cấp quyền'}<ChevronRight/></span>} action={openScreen}/>}
   <Row title="Quyền trên PC" icon={<ShieldCheck/>} color="violet" end={<span className="remote-link-state">{controls?.access?.waiting?'Chờ duyệt':controls?.access?controls.access.enabled.length+(typeof controls.monitor?.screen==='boolean'?'/7':typeof controls.monitor?.screenshot==='boolean'?'/6':controls.monitor?'/5':'/4'):null}<ChevronRight/></span>} action={()=>show('access')}/>
   <Row title="Nguồn PC" icon={<Power/>} color="violet" action={()=>show('power')}/>
   <Row title="Terminal" icon={<SquareTerminal/>} color="green" action={()=>show('terminal')}/>
   <Row title="Truy cập từ xa" icon={<Globe2/>} color={p.remoteAvailable?'green':''} end={<span className="remote-link-state">{p.remoteAvailable?'Đã bật':p.remoteEnabled?'Đang chờ':'Đã tắt'}<ChevronRight/></span>} action={internet}/>
  </div>
  {local&&<div className="panel"><Latency link={local} measure={()=>send('benchmark')}/></div>}
  <div className="phone-seal"><ShieldCheck/>Đã mã hóa đầu cuối</div>
  <Button className="ghost full red" onClick={()=>show('disconnect')}><Unlink/>Ngắt kết nối</Button>
 </>
 const settings=<><PageHeader title="Cài đặt"/>
  <div className="panel"><Row title={p.name} sub={p.ip||'Chưa kết nối Wi-Fi'} icon={<Smartphone/>} color="violet"/>
    <Row title="Ưu tiên độ trễ thấp" icon={<Radio/>} color="green" end={<Switch label="Ưu tiên độ trễ thấp" value={p.fast} set={value=>send('fast',{value})}/>}/>
    <Row title="Báo khi cần phản hồi" icon={<BellRing/>} color="violet" sub={alerts.enabled&&!alerts.granted?'Android đang chặn thông báo':undefined} end={<Switch label="Báo khi cần phản hồi" value={alerts.enabled} set={value=>send('replyAlerts',{value})}/>}/>
    {alerts.enabled&&!alerts.granted&&<Row title="Cấp quyền thông báo" sub="Cho phép hiện câu hỏi khi dùng ứng dụng khác" icon={<BellRing/>} action={()=>send('alertPermission')}/>}
    {alerts.background&&alerts.granted&&active&&!alerts.running&&<Row title="Kết nối nền chưa sẵn sàng" sub="Chạm để thử lại khi ứng dụng đang mở" icon={<RefreshCw/>} action={()=>send('background',{value:true})}/>}
    <Row title="Quyền và kết nối nền" icon={<ShieldCheck/>} color="green" action={()=>show('device')}/>
    {active&&<Row title="Quyền trên PC" icon={<ShieldCheck/>} color="violet" action={()=>show('access')}/>}
    {active&&<Row title="Theo dõi PC" icon={<MonitorDot/>} color="green" sub="Tiết kiệm pin, nhạc và bố cục tiện ích" action={()=>show('desk')}/>}
    <Row title="Dữ liệu di động" icon={<Signal/>} color="green" sub={usageText(usage)} action={()=>show('usage')}/>
    <Row title="Ảnh và video" icon={<Images/>} color="blue" action={()=>show('media')}/>
    <Row title="Bộ nhớ tạm" icon={<HardDrive/>} color="violet" action={()=>show('storage')}/>
    <Row title="Giao diện sáng" icon={light?<Sun/>:<Moon/>} end={<Switch label="Giao diện sáng" value={light} set={theme}/>}/>
    <Row title="Hướng dẫn kết nối" icon={<CircleHelp/>} action={()=>show('help')}/>
    <Row title="Điều khiển từ PC" sub={p.touchReady?'Đã bật dịch vụ chạm':undefined} icon={<MonitorSmartphone/>} action={()=>show('touch')}/>
  </div>
  <GroupTitle extra={pickPcButton(false)}>Máy tính đã ghép</GroupTitle>
  <div className="panel">{p.saved.length?p.saved.map(d=><Row title={d.alias||d.name} key={d.id} sub={active&&d.id===p.selected?'Đã kết nối':'Đã ghi nhớ'} icon={<Monitor/>} end={<IconButton label={'Quên '+d.name} onClick={()=>{setForget(d.id);show('forget')}}><Unlink/></IconButton>}/>):<p className="empty-text">Chưa ghép máy tính.</p>}</div>
  <div className="panel"><UpdateRow update={update} open={()=>show('updates')}/><Row icon={<Info/>} title={'Umi Link · '+update.current} action={()=>send('notices')} end={<ChevronRight/>}/></div>

 </>
 const view=active||page==='settings'?page:'home'
 return <DataAllowance.Provider value={usage}><div className="phone-shell">
  {usage&&<UsageBanner u={usage} usb={active&&p.via==='usb'} open={()=>show('usage')}/>}
  {active&&controls?.pending&&<PowerBanner pending={controls.pending}/>}
  {view==='monitor'&&<MonitorPage key={p.selected+':'+(controls?.monitor?.scope||'')} phone={p} options={controls?.monitor} quota={quota} shareQuota={shareQuota} full={immersive} expand={expand} access={()=>show('access')} pending={state.pending.length} chats={()=>go('chats')} screen={openScreen}
   board={board} save={save} editing={editing} cancel={()=>arrange(false)} settings={()=>show('desk')}/>}
  {view==='screen'&&<ScreenPage key={p.selected+':'+(controls?.monitor?.scope||'')} phone={p} options={controls?.monitor} access={()=>show('access')} close={()=>go(origin)} modal={!!sheet}/>}
  <div className="mobile-scroll scroll" hidden={view==='chats'||view==='monitor'||view==='screen'} key={view+(verify?'pair':active?'online':'scan')}>
   <div className={'mobile-page '+(view==='home'?(active?'connected-page':'scanning'):'')}>
    {view==='settings'?settings:verify?pairing:active?online:scanpage}
   </div>
  </div>
  <MonitorMenu.Provider value={()=>{back();go('monitor')}}><PcPicker.Provider value={switcher}><PowerMenu.Provider value={()=>{back();show('power')}}>{children}</PowerMenu.Provider></PcPicker.Provider></MonitorMenu.Provider>
  {!verify&&view!=='chats'&&view!=='screen'&&!(view==='monitor'&&(immersive||editing))&&<nav className="mobile-nav">
   {tabs.filter(([tab])=>active||tab!=='monitor').map(([tab,name,Icon])=><button type="button" className={view===tab?'selected':''} disabled={!active&&tab==='chats'} key={tab} onClick={()=>go(tab)}><div><Icon/>{tab==='chats'&&state.pending.length>0&&<Dot/>}</div>{name}</button>)}
  </nav>}
  {sheet==='access'&&active&&<PcAccess key={p.selected} phone={p} controls={controls} close={close}/>}
  {sheet==='desk'&&active&&<MonitorSettings board={board} save={save} close={close} edit={()=>{close();arrange(true);go('monitor')}}/>}
  {sheet==='usage'?<DataUsageSheet close={close}/>:sheet==='pcs'?<HostPicker phone={p} blocked={!!controls?.pending} close={close} add={addPc}/>:sheet==='terminal'&&active?<TerminalSheet name={p.host} enabled={!!controls?.terminal} close={close}/>:sheet==='media'?<MediaSettings close={close}/>:sheet==='storage'?<StoragePanel close={close}/>:sheet==='updates'?<UpdateSheet update={update} close={close}/>:sheet==='device'?<DevicePanel phone={p} alerts={alerts} info={device} close={close} touch={()=>show('touch')}/>:sheet==='power'&&active&&!controls?.pending?<PowerPanel yoga={yoga} phone={p} controls={controls} close={close} busy={state.active.length>0}/>:
   sheet==='internet'?<Sheet title="Truy cập từ xa" icon={<Globe2/>} close={close}>
    {p.remoteEnabled?<><Row icon={<ShieldCheck/>} title={p.host||'Máy tính'} sub={p.remoteAvailable?'Đã đăng ký Internet':'Đang chờ địa chỉ'} color="green"/>
     <p>Chế độ Tự động ưu tiên USB, sau đó đến Wi-Fi và Internet.</p>
     {p.remoteHint&&<p>{p.remoteHint}</p>}
     <details className="manual-route"><summary>Nhập địa chỉ thủ công</summary>
      <p>Trên PC, mở Tùy chọn Internet để sao chép tên miền.</p>
      <input className="field" value={address} placeholder="link.example.com" aria-label="Địa chỉ Internet" autoCapitalize="off" inputMode="url" spellCheck={false} onChange={e=>setAddress(e.target.value)}/>
      <Button className="full" disabled={!address.trim()} onClick={()=>{send('remoteAddress',{id:p.selected,value:address.trim()});close()}}>Lưu địa chỉ</Button>
     </details>
     {p.remoteAvailable&&<Button className="primary full" onClick={()=>{send('mode',{value:'remote'});close()}}><Globe2/>Dùng Internet</Button>}
    </>:!p.selected&&p.saved.some(d=>d.available)?<>
     {p.saved.filter(d=>d.available).map(d=><Row key={d.id} icon={<Monitor/>} title={d.alias||d.name} action={()=>{if(changePc(d.id,'remote'))close()}}/>)}
    </>:<><p>Trên PC, mở <b>Tổng quan → Dùng từ xa</b>. Kết nối điện thoại qua USB hoặc Wi-Fi, chọn đúng máy rồi bật Internet.</p>
     <Button className="primary full" onClick={close}>Đã hiểu</Button></>}
   </Sheet>:p.invite?<PhoneInvite key={p.invite.qr} offer={p.invite} close={skip}/>:p.manual?<Sheet title="Kết nối bằng IP" close={skip} icon={<Network/>}>
    {p.ip?<><p>Trên PC, mở <b>Thiết bị → Kết nối bằng IP</b>, sau đó nhập địa chỉ điện thoại bên dưới.</p>
    <div className="ip-display"><CopyLine text={p.ip}/></div><div className="pair-name"><LoaderCircle className="spin" size={16}/>Chờ PC kết nối trong 2 phút</div></>:<p>Kết nối điện thoại với Wi-Fi rồi thử lại.</p>}
    <div className="sheet-buttons"><Button className="full" onClick={skip}>Hủy</Button></div>
  </Sheet>:sheet==='help'?<Sheet title="Hướng dẫn kết nối" close={close} icon={<CircleHelp/>}>
    <p>Trên PC, nhấn <b>Ghép thiết bị</b>. Trên điện thoại, chọn <b>Mã ghép và QR</b>.</p>
    <Row icon={<QrCode/>} color="violet" title="Cùng mạng Wi-Fi" sub="Dùng PC quét QR hoặc nhập 6 số. PC có thể cắm Ethernet."/>
    <Row icon={<Usb/>} color="blue" title="Cáp USB" sub="Nếu đã bật gỡ lỗi USB, cắm cáp rồi chọn PC."/>
    <Row icon={<Globe2/>} color="green" title="Qua Internet" sub="Trên PC chọn Tổng quan → Dùng từ xa. Giữ Umi Link đang chạy."/>
    <p>Chỉ xác nhận khi mã kiểm tra trên cả hai màn hình giống nhau. Để chia sẻ thư mục, mở <b>Dự án</b> trên PC.</p>
    <Button className="primary full" onClick={close}>Đã hiểu</Button>
  </Sheet>:sheet==='touch'?<Sheet title="Điều khiển từ PC" close={close} icon={<MonitorSmartphone/>}>
    <p>Trong chế độ Umi Link, Android cần quyền Trợ năng để nhận thao tác chạm, vuốt và các phím điều hướng từ PC. Dịch vụ không đọc nội dung cửa sổ.</p>
    <p>Trong Trợ năng, chọn <b>Ứng dụng đã tải xuống → Umi Link</b>. Bạn có thể tắt quyền ở cùng vị trí sau khi dùng. Khi có yêu cầu chiếu, bạn vẫn cần cho phép điều khiển từng phiên.</p>
    <p>Với cáp USB đã bật gỡ lỗi, chế độ scrcpy trên PC hoạt động độc lập.</p>
    <Button className="primary full" onClick={()=>send('touchSettings')}>Mở cài đặt Trợ năng</Button>
  </Sheet>:sheet==='disconnect'||sheet==='forget'?<Sheet title={sheet==='forget'?'Quên máy tính?':'Ngắt kết nối?'} close={close}>
    <p>{sheet==='forget'?'Bạn cần xác nhận lại mã khi ghép máy tính này lần sau.':'Tác vụ đang chạy vẫn tiếp tục trên PC. Bạn có thể kết nối lại bất cứ lúc nào.'}</p>
    <div className="sheet-buttons"><Button onClick={close}>Hủy</Button><Button className="danger" onClick={()=>{if(sheet==='forget'){forgetPhoneData(forget);send('forget',{id:forget})}else skip();close();go('home')}}>{sheet==='forget'?'Quên máy':'Ngắt kết nối'}</Button></div>
  </Sheet>:null}
 </div></DataAllowance.Provider>
}
