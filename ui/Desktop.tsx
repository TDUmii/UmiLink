import {useEffect, useState, type ReactNode} from 'react'
import {
  Activity, ArrowRight, Cable, Check, ChevronRight, CircleHelp, CirclePause, CirclePlay,
  Download, Ellipsis, FolderClosed, FolderOpen, FolderPlus, FolderKanban, Info, Laptop,
  LayoutDashboard, LoaderCircle, LockKeyhole, MessagesSquare, Monitor, Moon, Music2, Network,
  PenLine, Plus, Power, QrCode, Radio, RefreshCw, Settings2, ShieldCheck, Smartphone,
  SquareTerminal, Sun, Trash2, Unlink, Usb, Wifi
} from 'lucide-react'
import {Globe2} from 'lucide-react'
import {MonitorDesigner} from './MonitorDesigner'
import {faces,safeDesign} from './deskTheme'
import {MonitorDot} from 'lucide-react'
import {RemoteGuide} from './RemoteGuide'
import {InternetRow,InternetSheet,DeviceName,DeviceRights,PowerBanner} from './Computer'
import {AndroidDownload,PairComputer} from './Pairing'
import {Landscape} from './Artwork'
import {UpdateNotice,UpdateButton,UpdateRow,UpdateSheet,useUpdates} from './Updates'
import {MirrorPage} from './Mirror'
import {QuotaBar} from './Quota'
import type {Quota} from './link'
import {MonitorSmartphone,MessageCircleQuestion,MessagesSquare as Conversation} from 'lucide-react'
import {send,usePackets,date,clock,ms,transport,type PC,type State,type Page,type Project} from './link'
import {Badge,Brand,Button,Code,CopyLine,Dot,ErrorBox,GroupTitle,IconButton,Latency,PageHeader,ProgressLine,ProjectMode,Row,Sheet,Switch,TitleBar} from './Shared'

interface Props {pc:PC;state:State;page:Page;go:(tab:Page)=>void;children:ReactNode;usbBusy:boolean;light:boolean;theme:()=>void;choose:(id:string)=>void;openReply:(ticket?:string)=>void;quota?:Quota}
const tabs=[['home','Tổng quan',LayoutDashboard],['mirror','Điện thoại',MonitorSmartphone],['chats','Hội thoại',MessagesSquare],['projects','Dự án',FolderKanban],['devices','Thiết bị',Smartphone]] as const
const setting=(key:string,value:unknown)=>send('setting',{key,value})

export function Desktop({pc,state,page,go,children,usbBusy,light,theme,choose,openReply,quota}:Props){
 const {network,device}=pc
 const [overlay,modal]=useState('')
 const [returnToRemote,resumeRemote]=useState(false)
 const [guidePhone,setGuidePhone]=useState('')
 const update=useUpdates()
 const openUpdates=()=>modal('updates')
 const pendingTurn=state.pending.find(p=>p.source!=='desktop'&&state.active.some(a=>a.thread===p.thread&&a.project===p.project))
 const inProgress=state.active[0]
 const updateWait=pc.power?{text:'Có lệnh nguồn đang đếm ngược. Chờ lệnh kết thúc hoặc hủy trước khi cài.',label:'Xem lệnh nguồn',show:()=>go('home')}:
   pendingTurn?{text:'Codex đang chờ bạn trả lời. Hãy xử lý yêu cầu trước khi mở lại Umi Link.',label:'Xem yêu cầu',show:()=>openReply(pendingTurn.ticket)}:
   inProgress?{text:'Umi Link đang chạy tác vụ. Chờ đến khi xong để cài bản mới.',label:'Xem hội thoại',show:()=>{choose(inProgress.project);go('chats')}}:
   pc.cast.state!=='idle'||!['idle','error'].includes(pc.mirror.state)?{text:'Kết thúc phiên chiếu điện thoại trước khi cài bản mới.',label:'Xem phiên chiếu',show:()=>go('mirror')}:undefined
 const [at,setAt]=useState(Date.now())
 const [name,setName]=useState(pc.name)
 const [ip,setIp]=useState('')
 const [item,setItem]=useState('')
 const [project,pick]=useState<Project|null>(null)
 const [index,setIndex]=useState(0)
 const [search,setSearch]=useState('')
 const link=network.links[index]||network.links[0]
 const paired=pc.paired,ready=state.status==='ready'
 const online=!!link,radio=pc.lan&&network.addresses.length>0&&!network.lanError
 const netReady=pc.remote?.internet&&pc.paired.some(d=>d.internet&&d.provisioned!==false)&&!pc.paused
 const heroIP=network.addresses[0]?.ip
 const opened=network.until>at
 const waiting=network.request
 usePackets(m=>{if(m.kind==='showUpdates'&&!waiting&&!overlay)openUpdates()})
 const isUSBon=pc.usb&&!pc.paused,usbReady=device.status==='ready'
 const yogaUSB=usbReady&&/^Lenovo YB1[-_]X90F$/i.test(device.name)
 const usbStatus=!isUSBon?'Đang tắt':yogaUSB?'Yoga Book · '+device.name:usbReady?device.name+(device.installed?' · Đã cài app':' · Chưa cài app'):
  ({absent:'Chưa cắm điện thoại',unauthorized:'Chờ cho phép gỡ lỗi trên điện thoại',multiple:'Hãy cắm một điện thoại duy nhất',missing:'Cần Android Platform Tools',off:'Đang tắt',error:device.error} as Record<string,string>)[device.status]||'Đang kiểm tra…'
 const lanStatus=!pc.lan||pc.paused?'Đang tắt':network.lanError||network.addresses.map(a=>a.name+' · '+a.ip).join(', ')||'Chưa có mạng nội bộ'
 useEffect(()=>{if(!opened)return;const t=setInterval(()=>setAt(Date.now()),1000);return()=>clearInterval(t)},[opened])
 useEffect(()=>{
  if(waiting){
   if(returnToRemote)setGuidePhone(waiting.kid||'')
   modal('')
  }else if(returnToRemote&&!overlay){
   resumeRemote(false);modal('remoteGuide')
  }
 },[waiting?.ticket,returnToRemote,overlay])
 const pair=()=>{if(pc.paused)setting('paused',false);if(!opened)send('permit',{value:true});setAt(Date.now());modal('pair')}
 const close=()=>{resumeRemote(false);modal('')}
 const guide=()=>{
   const joined=pc.network.links
   setGuidePhone(joined.length===1?joined[0].kid:pc.paired.length===1?pc.paired[0].kid:'')
   modal('remoteGuide')
 }
 const guidePair=()=>{resumeRemote(true);pair()}
 const open=(id:string)=>{choose(id);go('chats')}
 const forget=(kid:string)=>{setItem(kid);modal('forget')}
 const usbAction=(action:string)=>send('usbAction',{action})
 function showUSB(){modal('usb')}
 function nav() {
  return <aside className="sidebar"><div className="brand-area"><Brand/></div>
    <div className="menu-list">{tabs.map(([key,title,Icon])=>
     <button type="button" key={key} className={'nav-item '+(page===key?'current':'')} onClick={()=>go(key)}><Icon/>{title}
     {key==='devices'&&online?<span className="nav-count">{network.links.length}</span>:key==='chats'&&state.active.length>0?<LoaderCircle className="spin nav-tail"/>:null}</button>)}</div>
    <div className="side-bottom"><button type="button" className={'nav-item '+(page==='settings'?'current':'')} onClick={()=>go('settings')}><Settings2/>Cài đặt</button>
     <div className="side-engine"><div className="engine-icon"><SquareTerminal/><Dot on={ready}/></div><div><strong>Codex</strong>
     <span>{ready?'Sẵn sàng':state.status==='starting'?'Đang khởi động':'Cần kiểm tra'}</span></div>
     {!ready&&<IconButton label="Kết nối lại" onClick={()=>send('retry')}><RefreshCw/></IconButton>}</div>
    </div>
   </aside>
 }
 const channels=<div className="panel channels">
   <GroupTitle extra={pc.remote&&<button type="button" onClick={guide} className="text-link remote-guide-open"><Globe2/>Dùng từ xa<ChevronRight/></button>}>Đường truyền</GroupTitle>
   <Row icon={<Usb/>} title="Cáp USB" sub={usbStatus} color="violet" end={<><IconButton label="Tùy chọn USB" onClick={showUSB}><Ellipsis/></IconButton><Switch label="Kết nối USB" disabled={pc.paused} value={isUSBon} set={v=>setting('usb',v)}/></>}/>
   <Row icon={<Wifi/>} title="Wi-Fi / LAN" sub={lanStatus} color="blue" end={<><IconButton label="Tùy chọn mạng" onClick={()=>modal('wifi')}><Ellipsis/></IconButton><Switch label="Phát hiện trong mạng LAN" disabled={pc.paused} value={pc.lan&&!pc.paused} set={v=>setting('lan',v)}/></>}/>
   <InternetRow pc={pc} open={start=>modal(start?'enableInternet':'internet')}/>
  </div>
 const downloadButton=<Button onClick={()=>modal('androidDownload')}><QrCode/>Tải app Android</Button>
 const pairButton=<Button className="primary" onClick={pair}><Plus/>Ghép thiết bị</Button>
 const hero=<section className={'hero '+(pc.paused?'paused':'')}>
  <Landscape connected={online}/>
  <div className="hero-text">
   <div className={'status-tag '+(online?'success':pc.paused?'gray':'')}><Dot pulse={!pc.paused} on={online}/>{online?'Đã kết nối':pc.paused?'Đã tạm dừng':radio||isUSBon||netReady?'Đang chờ kết nối':'Chưa bật kết nối'}</div>
   <h2>{online?link.name:pc.name}</h2>
   <div className="hero-detail">{online?<><span><Monitor/>{pc.name}</span><i/><span>{link.via==='usb'?<Usb/>:link.via==='remote'?<Globe2/>:<Wifi/>}{transport(link.via)}</span></>:pc.paused?'Các kết nối từ điện thoại đang tạm dừng.':radio?<><Network/>{heroIP&&<CopyLine text={heroIP}/>}</>:isUSBon?<><Usb/>USB trực tiếp</>:netReady?<><Globe2/>{pc.remote?.tunnel?.phase==='ready'?'Internet sẵn sàng':'Đang mở Internet'}</>:'Bật kết nối ở mục Đường truyền.'}</div>
   <div className="hero-actions">{online?<Button className="hero-button" onClick={()=>go('mirror')}><MonitorSmartphone/>Xem điện thoại<ArrowRight/></Button>:pc.paused?<Button className="hero-button" onClick={()=>setting('paused',false)}><CirclePlay/>Bật kết nối</Button>:
   <button type="button" className="text-link" onClick={()=>modal('guide')}><CircleHelp/>Hướng dẫn kết nối<ChevronRight/></button>}</div>
  </div>
 </section>
 const devices=<div className="panel devices-card">
  <GroupTitle extra={<button className="text-link" onClick={()=>go('devices')}>Quản lý<ChevronRight/></button>}>Thiết bị của bạn</GroupTitle>
  {paired.length===0?<div className="empty-device"><div className="empty-symbol"><Smartphone/><span><Plus/></span></div><div><strong>Chưa ghép điện thoại</strong><p>Mở Mã ghép và QR trên điện thoại để bắt đầu.</p></div></div>:
   [...paired].sort((a,b)=>Number(network.links.some(x=>x.kid===b.kid))-Number(network.links.some(x=>x.kid===a.kid))).slice(0,2).map(d=>{
     const l=network.links.find(x=>x.kid===d.kid)
     return <Row key={d.kid} icon={<Smartphone/>} color={l?'green':''} title={d.name} sub={l?'Đã kết nối qua '+transport(l.via):'Ngoại tuyến'} end={l?<span className="live-ms mono">{ms(l.rtt)} ms</span>:<ChevronRight size={16}/>} action={()=>go('devices')}/>
   })}
 </div>
 const monitorDesign=<Row icon={<MonitorDot/>} color="green" title="Giao diện Theo dõi" action={()=>modal('monitorDesign')} end={<span className="remote-link-state">{faces[safeDesign(pc.monitorDesign).layout]}<ChevronRight/></span>}/>
 const control=<div className="panel control-panel">
  <GroupTitle>Codex trên điện thoại</GroupTitle>
  {monitorDesign}
  <Row icon={<Conversation/>} color="violet" title="Hội thoại và dự án" action={()=>go('projects')}/>
  <Row icon={<MessageCircleQuestion/>} color="blue" title="Câu hỏi từ Codex Desktop" sub={pc.library?undefined:'Bật đồng bộ trong Dự án'} end={<Switch label="Câu hỏi từ Codex Desktop" disabled={!pc.library} value={pc.library&&pc.desktopQuestions} set={v=>setting('desktopQuestions',v)}/>}/>
  {state.pending.length>0&&<Button className="thin full" onClick={()=>openReply()}><MessageCircleQuestion/>{state.pending.length} yêu cầu chờ phản hồi<ChevronRight/></Button>}
 </div>
 const home=<>
  <PageHeader title="Tổng quan"><div className="desktop-actions"><UpdateButton update={update} open={openUpdates}/>{downloadButton}{pairButton}</div></PageHeader>
  {state.status==='error'&&<ErrorBox text={state.error} action={()=>send('retry')}/>}
  {hero}
  <div className="home-grid"><div className="stack">{channels}
   <div className="panel shared-card"><GroupTitle extra={<button className="text-link" onClick={()=>go('projects')}>Xem tất cả<ChevronRight/></button>}>Dự án đã chia sẻ</GroupTitle>
    {pc.folders.length?pc.folders.slice(0,3).map(f=><Row key={f.id} title={f.name} sub={f.path} icon={<FolderClosed/>} color="gold" end={<ProjectMode project={f}/>} action={()=>open(f.id)}/>):<Row title="Thêm thư mục dự án" icon={<FolderPlus/>} action={()=>go('projects')}/>}
   </div>
  </div><div className="stack">{devices}{control}
   {online?<div className="panel"><Latency link={link} measure={()=>send('benchmark',{kid:link.kid})}/></div>:
    <div className="panel safety-note"><div className="row-icon green"><ShieldCheck/></div><div><strong>Kết nối riêng tư</strong><p>Chỉ điện thoại đã được bạn xác nhận mới có thể truy cập các dự án đã chia sẻ.</p></div></div>}
  </div></div>
 </>
 const projects=<>
   <PageHeader title="Dự án"><Button className="primary" onClick={()=>send('folder',{action:'pick'})}><FolderPlus/>Chọn thư mục</Button></PageHeader>
   <div className="panel sidebar-sharing">
    <Row title="Đồng bộ thanh bên Codex" icon={<MessagesSquare/>} color="violet"
      sub={pc.paired.some(d=>d.desktopChat)?'Thiết bị có Toàn quyền Codex dùng quyền của phiên PC.':pc.library?'Mặc định chỉ đọc, trừ thư mục được phép sửa.':undefined}
      end={<Switch label="Đồng bộ thanh bên Codex" value={pc.library} set={v=>v?modal('library'):setting('library',false)}/>}/>
   </div>
   <div className="panel project-list">
    <GroupTitle extra={<span className="tag">{pc.folders.length}</span>}>{pc.library?'Thư mục đặt quyền riêng':'Đã chia sẻ với điện thoại'}</GroupTitle>
    {pc.paired.some(d=>d.desktopChat)&&<p className="fine">Quyền thư mục bên dưới áp dụng cho chế độ cơ bản. Quản lý Toàn quyền Codex trong Thiết bị.</p>}
    {pc.folders.length?pc.folders.map(f=><div key={f.id} className="project-row">
     <Row icon={<FolderClosed/>} color="gold" title={f.name} sub={f.path} end={<>
      <Button className="thin permission-button" onClick={()=>{pick(f);modal('write')}}>{f.write?<PenLine/>:<LockKeyhole/>}{f.write?'Được sửa':'Chỉ đọc'}</Button>
      <IconButton label="Mở thư mục" onClick={()=>send('folder',{action:'open',project:f.id})}><FolderOpen/></IconButton>
      <IconButton label="Ngừng chia sẻ" onClick={()=>{pick(f);modal('remove')}}><Trash2/></IconButton>
      <Button className="thin" onClick={()=>open(f.id)}>Hội thoại<ArrowRight/></Button></>}/>
     </div>):<p className="empty-text">Chưa có dự án. Thêm thư mục hoặc chọn dự án gần đây bên dưới.</p>}
   </div>
   <div className="panel recent-projects">
    <GroupTitle extra={<IconButton label="Tải lại dự án" onClick={()=>send('refreshProjects')}><RefreshCw/></IconButton>}>Gần đây trong Codex</GroupTitle>
    <input className="field" placeholder="Tìm tên hoặc đường dẫn…" value={search} onChange={e=>setSearch(e.target.value)}/>
    {pc.recent.filter(p=>!pc.folders.some(f=>f.path?.toLowerCase()===p.toLowerCase())&&p.toLowerCase().includes(search.toLowerCase())).map(p=>
     <Row key={p} title={p.split('\\').pop()} sub={p} icon={<FolderClosed/>} end={<Button className="thin" onClick={()=>send('folder',{action:'add',path:p})}><Plus/>Chia sẻ</Button>}/>)}
    {(!pc.recent.length||pc.recent.every(p=>pc.folders.some(f=>f.path===p)||!p.toLowerCase().includes(search.toLowerCase())))&&<p className="empty-text">Không có dự án khác phù hợp.</p>}
   </div>
 </>
 const members=<>
  <PageHeader title="Thiết bị"><div className="desktop-actions">{downloadButton}{pairButton}</div></PageHeader>
  <div className="panel">
   <GroupTitle>Điện thoại đã ghép</GroupTitle>
   {!paired.length&&<p className="empty-text">Nhấn Ghép thiết bị để nhập mã hoặc quét QR từ điện thoại.</p>}
   {paired.map(d=>{
    const l=network.links.find(x=>x.kid===d.kid)
    return <div key={d.kid} className="trusted-device"><Row title={<DeviceName device={d}/>} icon={<Smartphone/>} color={l?'green':''} sub={l?(l.ip||transport(l.via))+' · '+ms(l.rtt)+' ms':'Đã ghép ngày '+date(d.added)} end={<>
     {l&&network.links.length>1&&<Button className="thin" onClick={()=>setIndex(network.links.indexOf(l))}><Activity/>{transport(l.via)}</Button>}
     <Button className="thin red" onClick={()=>forget(d.kid)}><Unlink/>Hủy ghép</Button></>}/>
     {pc.remote&&<DeviceRights device={d} terminalOnline={!!l?.terminal}/>}
    </div>
   })}
  </div>
  <div className="home-grid"><div className="stack">{channels}
    <div className="panel"><GroupTitle>Hoạt động gần đây</GroupTitle>{pc.log.length?pc.log.slice(0,6).map((e,i)=><div className="log-line" key={i}><span className="mono">{clock(e.at)}</span>{e.text}</div>):<p className="empty-text">Chưa có kết nối trong phiên này.</p>}</div>
   </div>
   <div className="stack">{link&&<div className="panel"><GroupTitle extra={<Badge via={link.via}/>}>{link.name}</GroupTitle><Latency link={link} measure={()=>send('benchmark',{kid:link.kid})}/></div>}
    <div className="panel"><Row icon={<Network/>} title="Kết nối bằng IP" action={()=>modal('wifi')}/><Row icon={<Cable/>} title="Cài đặt qua USB" action={showUSB}/></div>
   </div>
  </div>
 </>
 const settings=<>
  <PageHeader title="Cài đặt"/>
  <div className="panel"><GroupTitle>Máy tính này</GroupTitle>
    <Row icon={<Monitor/>} color="violet" title={pc.name} end={<Button className="thin" onClick={()=>{setName(pc.name);modal('name')}}><PenLine/>Đổi tên</Button>}/>
    <Row icon={<CirclePause/>} title="Tạm dừng kết nối" end={<Switch label="Tạm dừng kết nối" value={pc.paused} set={v=>setting('paused',v)}/>}/>
    {monitorDesign}
    <Row icon={<Monitor/>} title="Thông số máy trên điện thoại" end={<Switch label="Chia sẻ thông số máy" value={pc.shareMonitor!==false} set={v=>setting('shareMonitor',v)}/>}/>
    <Row icon={<Music2/>} title="Bài đang phát" sub="Tên bài, nghệ sĩ và tiến độ · cần quyền Âm thanh PC và thông số máy qua Wi-Fi nội bộ hoặc USB" end={<Switch label="Chia sẻ bài đang phát" value={pc.shareNowPlaying!==false} set={v=>setting('shareNowPlaying',v)}/>}/>
    <Row icon={<Activity/>} title="Hạn mức Codex trên điện thoại" end={<Switch label="Chia sẻ hạn mức" value={pc.shareQuota} set={v=>setting('shareQuota',v)}/>}/>
    <Row icon={<Laptop/>} title="Thu nhỏ xuống khay hệ thống" end={<Switch label="Thu nhỏ xuống khay hệ thống" value={pc.minimize} set={v=>setting('minimize',v)}/>}/>
    <Row icon={light?<Sun/>:<Moon/>} title="Giao diện sáng" end={<Switch label="Giao diện sáng" value={light} set={theme}/>}/>
  </div>
  <div className="panel"><GroupTitle>Codex và hỗ trợ</GroupTitle>
   <Row icon={<SquareTerminal/>} title="Codex trên máy tính" sub={state.error|| (ready?(state.desktopRuntime?'ChatGPT · Codex':'Codex cài riêng')+' · '+state.models.length+' mô hình':'Đang khởi động…')} end={<Button className="thin" disabled={state.active.length>0} onClick={()=>send('retry')}><RefreshCw/>Kết nối lại</Button>}/>
   <Row icon={<CircleHelp/>} title="Hướng dẫn kết nối" action={()=>modal('guide')}/>
   <UpdateRow update={update} open={openUpdates}/>
   <Row icon={<Info/>} title="Umi Link" sub={'Phiên bản '+pc.version+' · Windows x64'} end={<Button className="thin red" onClick={()=>send('window',{action:'quit'})}><Power/>Thoát ứng dụng</Button>}/>
  </div>
 </>
 return <div className="desktop-shell">
  {nav()}<main className="desktop-main"><TitleBar><QuotaBar q={quota}/></TitleBar>
   {pc.cast.state!=='idle'&&page!=='mirror'&&<div className="sharing-banner"><Dot/><span>{pc.cast.name} · {pc.cast.state==='running'?'Đang chiếu điện thoại':'Chờ xác nhận'}</span><button onClick={()=>go('mirror')}>Mở màn hình</button><button onClick={()=>send('castStop')}>Dừng</button></div>}
   {pc.mirror.state==='running'&&page!=='mirror'&&<div className="sharing-banner"><Dot/><span>Đang chiếu Android qua scrcpy</span><button onClick={()=>send('mirror',{action:'stop'})}>Dừng chiếu</button></div>}
   {pc.power&&<PowerBanner pending={pc.power} desktop/>}
   {!pc.power&&!waiting&&<UpdateNotice update={update} open={openUpdates}/>}
   <div key={page==='chats'?'chat':page} className="scroll body-page" hidden={page==='chats'}><div className="page-width">
    {page==='home'?home:page==='mirror'?<MirrorPage pc={pc} usb={showUSB} guide={()=>modal('mirrorHelp')}/>:page==='devices'?members:page==='projects'?projects:settings}
   </div></div>
   {children}
  </main>
  {waiting?<Sheet title="Xác nhận ghép đôi" close={()=>send('confirm',{ticket:waiting.ticket,accept:false})} icon={<ShieldCheck/>}>
    <Row icon={<Smartphone/>} color="green" title={waiting.name} sub={'Yêu cầu qua '+transport(waiting.via)} end={<ProgressLine until={waiting.expires}/>}/>
    <p>Chỉ cho phép nếu mã dưới đây trùng với mã đang hiện trên điện thoại của bạn.</p>
    <Code value={waiting.code}/>
    <div className="sheet-buttons"><Button onClick={()=>send('confirm',{ticket:waiting.ticket,accept:false})}>Từ chối</Button><Button className="primary" disabled={waiting.confirmed} onClick={()=>send('confirm',{ticket:waiting.ticket,accept:true})}>{waiting.confirmed?<LoaderCircle className="spin"/>:<Check/>}{waiting.confirmed?'Chờ điện thoại':'Khớp mã, cho phép'}</Button></div>
  </Sheet>:overlay==='androidDownload'?<AndroidDownload close={close} pair={pc.paused?undefined:pair}/>:
   overlay==='monitorDesign'?<MonitorDesigner design={pc.monitorDesign} close={close}/>:
   overlay==='remoteGuide'&&pc.remote?<RemoteGuide pc={pc} initial={guidePhone} pair={guidePair} close={close} advanced={()=>modal('internet')}/>:
   overlay==='updates'?<UpdateSheet update={update} close={close} waitingFor={updateWait}/>:(overlay==='internet'||overlay==='enableInternet')&&pc.remote?<InternetSheet pc={pc} enableOnOpen={overlay==='enableInternet'} close={close} devices={()=>{close();go('devices')}}/>:overlay==='pair'?<PairComputer pc={pc} close={close} usb={showUSB} ip={()=>modal('wifi')}/>:overlay==='usb'?<Sheet title="Kết nối USB" close={close} icon={<Usb/>}>
    <Row icon={<Cable/>} title="Dùng cáp trực tiếp" sub={usbStatus} end={<Switch label="Dùng USB" value={pc.usb} set={v=>setting('usb',v)}/>}/>
    {(pc.yogaBound||yogaUSB)&&<Row icon={<Moon/>} title="Cho Yoga Book ngủ từ xa" color="violet"
     sub={pc.yogaBound?'Chỉ máy đã liên kết qua USB. Điện thoại cần quyền Nguồn PC và xác thực mỗi lần.':'Liên kết Lenovo YB1-X90F đang cắm. Không cần cài ứng dụng trên máy tính bảng.'}
     end={<Switch label="Cho Yoga Book ngủ từ xa" disabled={usbBusy} value={!!pc.yogaBound} set={v=>usbAction(v?'bindYoga':'forgetYoga')}/>}/>}
    {yogaUSB?<p>Giữ Yoga Book cắm USB và để PC hoạt động. Trên điện thoại đã ghép, vào <b>Kết nối → Yoga Book → Cho ngủ</b>. Để dùng khi ra ngoài, bật <b>Internet</b> cho điện thoại. Yoga Book không cần cài Umi Link.</p>:
     <ol><li>Cắm cáp dữ liệu và mở khóa điện thoại.</li><li>Bật gỡ lỗi USB trong Tùy chọn nhà phát triển. Chọn Cho phép khi Android hỏi.</li><li>Mở Umi Link trên điện thoại rồi chọn PC này.</li></ol>}
    {network.usbError&&<ErrorBox text={network.usbError}/>}
    {device.status==='missing'&&<p>Cần tải Android Platform Tools từ Google. Vui lòng xem <button className="text-link" onClick={()=>send('sdkLicense')}>điều khoản Android SDK</button> trước khi đồng ý tải.</p>}
    {yogaUSB?<div className="sheet-buttons"><Button onClick={()=>{close();go('devices')}}><ShieldCheck/>Quyền điện thoại</Button><Button className="primary" onClick={close}>Xong</Button></div>:
    <div className="sheet-buttons">{device.status==='missing'?<Button className="primary" disabled={usbBusy} onClick={()=>usbAction('tools')}><Download/>Đồng ý và tải</Button>:
     <>{usbReady&&<Button disabled={usbBusy} onClick={()=>usbAction('install')}><Download/>{device.installed?'Cài lại':'Cài ứng dụng'}</Button>}
     <Button className="primary" disabled={usbBusy||!usbReady||!device.installed} onClick={()=>usbAction('open')}>{usbBusy?<LoaderCircle className="spin"/>:<Smartphone/>}Mở trên điện thoại</Button></>}</div>}
  </Sheet>:overlay==='wifi'?<Sheet title="Kết nối Wi-Fi / LAN" close={close} icon={<Wifi/>}>
    <Row icon={<Radio/>} title="Cho điện thoại tìm PC" sub={lanStatus} end={<Switch label="Dùng mạng LAN" value={pc.lan} set={v=>setting('lan',v)}/>}/>
    <p>PC có thể cắm Ethernet. Điện thoại cần ở cùng mạng nội bộ và các thiết bị phải liên lạc được với nhau.</p>
    <h3>Khi điện thoại không tìm thấy PC</h3><p>Mở <b>Kết nối bằng IP</b> trong Umi Link trên điện thoại. Nhập IPv4 hiện trên điện thoại vào đây.</p>
    <form onSubmit={e=>{e.preventDefault();if(!opened)send('permit',{value:true});send('dial',{ip});close()}}>
    <input className="field mono" placeholder="IPv4 của điện thoại" required value={ip} onChange={e=>setIp(e.target.value.trim())}/>
    <div className="sheet-buttons"><Button onClick={close}>Hủy</Button><button className="btn primary" type="submit" disabled={!radio||pc.paused||!ip}>Kết nối<ArrowRight/></button></div></form>
  </Sheet>:overlay==='guide'?<Sheet title="Kết nối điện thoại" close={close} icon={<CircleHelp/>}>
    <p>Nếu điện thoại chưa cài Umi Link, chọn <b>Tải app Android</b> ở Tổng quan rồi dùng camera điện thoại quét mã.</p>
    <p>Chọn <b>Ghép thiết bị</b>. Trên điện thoại, mở <b>Mã ghép và QR</b>. Dùng PC quét QR hoặc nhập 6 số rồi đối chiếu mã xác nhận trên cả hai màn hình.</p>
    <Row icon={<Usb/>} color="violet" title="Qua cáp USB" sub="Kết nối trực tiếp qua gỡ lỗi USB" action={showUSB}/>
    <Row icon={<Wifi/>} color="blue" title="Qua Wi-Fi" sub="Điện thoại cùng mạng với PC" action={()=>modal('wifi')}/>
    <Row icon={<Globe2/>} color="green" title="Qua Internet" sub="Cấp quyền cho điện thoại đã ghép trong Thiết bị." action={()=>{close();go('devices')}}/>
    <p>Trong <b>Dự án</b>, thêm thư mục muốn dùng và chọn quyền. Sau đó mở <b>Hội thoại</b> trên điện thoại để gửi yêu cầu cho Codex.</p>
    <div className="sheet-buttons">{pairButton}</div>
  </Sheet>:overlay==='name'?<Sheet title="Đổi tên PC" close={close}>
    <input className="field" value={name} maxLength={44} onChange={e=>setName(e.target.value)}/><div className="sheet-buttons"><Button onClick={close}>Hủy</Button><Button className="primary" disabled={!name.trim()} onClick={()=>{setting('name',name);close()}}>Lưu tên</Button></div>
  </Sheet>:overlay==='forget'?<Sheet title="Hủy ghép điện thoại?" close={close}><p>Ngắt kết nối và xóa quyền truy cập của <b>{paired.find(d=>d.kid===item)?.name}</b>. Muốn dùng lại, bạn cần xác nhận mã mới.</p><div className="sheet-buttons"><Button onClick={close}>Hủy</Button><Button className="danger" onClick={()=>{send('forget',{kid:item});close()}}>Hủy ghép</Button></div></Sheet>:
   overlay==='library'?<Sheet title="Đồng bộ thanh bên Codex?" close={close} icon={<MessagesSquare/>}>
    <p>Điện thoại đã ghép có thể xem tên dự án, mở nội dung các cuộc trò chuyện trên máy này, kể cả kho lưu trữ, và gửi yêu cầu cho Codex.</p>
    {pc.desktopQuestions&&<p>Thiết bị cũng có thể trả lời biểu mẫu đang mở trong Codex Desktop. Có thể tắt riêng quyền này ở Tổng quan.</p>}
    <p>Điện thoại cơ bản dùng quyền từng thư mục. Với thiết bị đã bật Toàn quyền Codex, các lệnh chạy theo quyền của phiên trên PC.</p>
    <div className="sheet-buttons"><Button onClick={close}>Hủy</Button><Button className="primary" onClick={()=>{setting('library',true);close()}}>Bật đồng bộ</Button></div>
   </Sheet>:overlay==='mirrorHelp'?<Sheet title="Xem Android trên PC" close={close} icon={<MonitorSmartphone/>}>
     <p>Dùng cáp USB đã cấp quyền hoặc kết nối gỡ lỗi không dây Android 11 trở lên. Nhấn Mở màn hình để mở cửa sổ scrcpy, sau đó bấm chuột vào điện thoại để thao tác.</p>
     <p>Trên một số máy Xiaomi, nếu xem được nhưng không chạm được, kiểm tra <b>Gỡ lỗi USB (Cài đặt bảo mật)</b> trong Tùy chọn nhà phát triển. Chỉ bật trên máy tính tin cậy.</p>
     <p>Đóng cửa sổ Android hoặc bấm Dừng chiếu để ngắt. Có thể tắt Gỡ lỗi không dây trong Android sau khi dùng Wi-Fi.</p>
   </Sheet>:project&&(overlay==='write'||overlay==='remove')?<Sheet title={overlay==='remove'?'Ngừng chia sẻ dự án?':project.write?'Chuyển sang chỉ đọc?':'Cho phép sửa dự án?'} close={close}>
    <b>{project.name}</b><p className="break">{project.path}</p><p>{overlay==='remove'?(pc.library?'Thư mục sẽ mất quyền riêng. Lịch sử trong thanh bên Codex vẫn được đồng bộ ở chế độ chỉ đọc.':'Dự án sẽ biến mất trên điện thoại. Các tệp và hội thoại vẫn được giữ trên PC.'): project.write?'Codex sẽ chạy ở chế độ chỉ đọc cho các lượt tiếp theo.':'Điện thoại đã ghép có thể yêu cầu Codex thay đổi tệp trong thư mục này. Hãy kiểm tra kỹ trước khi chấp nhận yêu cầu chạy lệnh ngoài giới hạn dự án.'}</p>
    <div className="sheet-buttons"><Button onClick={close}>Hủy</Button><Button className={overlay==='remove'?'danger':'primary'} onClick={()=>{send('folder',{action:overlay,project:project.id,value:!project.write});close()}}>Xác nhận</Button></div></Sheet>:null}
 </div>
}
