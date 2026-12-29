import {memo,useEffect,useRef,useState,type ReactNode} from 'react'
import {Check,ChevronDown,ChevronRight,CircleAlert,Copy,FileCode2,Globe,LoaderCircle,RefreshCw,SquareTerminal,Wrench} from 'lucide-react'
import {clock,copy,send,uid,usePackets,type Part} from './link'
import {ErrorBox,IconButton,Loader,Sheet} from './Shared'

const stateNames:Record<string,string>={inProgress:'Đang chạy',completed:'Đã xong',failed:'Lỗi',declined:'Đã từ chối',interrupted:'Đã dừng',cancelled:'Đã hủy'}
function failed(p:Part){return p.state==='failed'||p.state==='declined'||(p.exitCode!=null&&p.exitCode!==0)}
function duration(n?:number|null){
 if(n==null||n<0)return ''
 if(n<1000)return n+' ms'
 if(n<60000)return (n/1000).toLocaleString('vi-VN',{maximumFractionDigits:1})+' giây'
 return Math.floor(n/60000)+' phút '+Math.floor((n%60000)/1000)+' giây'
}
function Icon({item}:{item:Part}){
 return item.kind==='file'?<FileCode2/>:item.kind==='web'?<Globe/>:item.kind==='mcp'?<Wrench/>:<SquareTerminal/>
}
function Status({row}:{row:Part}){
 return row.state==='inProgress'?<LoaderCircle className="spin"/>:failed(row)?<CircleAlert className="act-bad"/>:row.state==='completed'?<Check className="act-check"/>:null
}
const ActivityGroup=memo(function ActivityGroup({items,open}:{items:Part[];open:(row:Part)=>void}){
 const [expanded,expand]=useState(false)
 const live=items.filter(i=>i.state==='inProgress').at(-1),problem=items.filter(failed).length
 const latest=live||items[items.length-1]
 const multi=items.length>1
 return <section className={'activity-group'+(live?' live':'')}>
  <button className="activity-toggle" onClick={()=>multi?expand(!expanded):open(latest)} aria-expanded={multi?expanded:undefined}>
   <Icon item={latest}/>
   <span className="activity-head">
    {multi&&!live?<span>{items.length} hoạt động{problem>0&&<em> · {problem} lỗi</em>}</span>:null}
    {!multi||live?<span className="activity-label">{latest.label||latest.text||'Hoạt động Codex'}</span>:<small>{latest.label||latest.text}</small>}
   </span>
   {multi&&live&&<span className="activity-count">{items.length}</span>}
   {!multi||live?<Status row={latest}/>:null}
   {multi&&expanded?<ChevronDown/>:<ChevronRight/>}
  </button>
  {multi&&expanded&&<div className="activity-list">
   {items.map(item=><button key={item.id} className="activity-line" onClick={()=>open(item)}>
     <Icon item={item}/><span><b>{item.label||item.text||'Hoạt động Codex'}</b>
       <small>{[item.time?clock(item.time):'',stateNames[item.state||''],duration(item.durationMs)].filter(Boolean).join(' · ')}</small></span>
     <Status row={item}/><ChevronRight/></button>)}
  </div>}
 </section>
})
export function timeline(parts:Part[],tools:boolean,render:(row:Part)=>ReactNode,open:(row:Part)=>void){
 const result:ReactNode[]=[]
 let group:Part[]=[]
 const flush=()=>{if(group.length){result.push(<ActivityGroup key={'group:'+group[0].id} items={group} open={open}/>);group=[]}}
 for(const row of parts){
  if(row.role==='tool'){
    if(tools||row.state==='inProgress')group.push(row)
    if(row.media?.length){flush();result.push(render({...row,role:'assistant',text:''}))}
  }
  else{flush();result.push(render(row))}
 }
 flush()
 return result
}
type Detail={command:string;output:string;cut:boolean;state:string;durationMs?:number|null;exitCode?:number|null;folder?:string}
function Snippet({label,content}:{label:string;content:string}){
 return <div className="act-code"><div><span>{label}</span><IconButton label={'Sao chép '+label.toLocaleLowerCase('vi-VN')} onClick={()=>copy(content)}><Copy/></IconButton></div>
  <pre className="scroll">{content}</pre></div>
}
export function ActivitySheet({row,thread,project,close}:{row:Part;thread:string;project:string;close:()=>void}){
 const [detail,show]=useState<Detail>(),[error,warn]=useState(''),[busy,loading]=useState(false)
 const rid=useRef(''),time=useRef(0)
 const command=row.kind==='command'
 const load=()=>{
  if(!command)return
  const request=rid.current=uid();warn('');loading(true)
  send('commandDetail',{rid:request,thread,project,item:row.id,cursor:row.source||''})
  clearTimeout(time.current)
  time.current=window.setTimeout(()=>{if(rid.current===request){loading(false);warn('Chưa nhận được kết quả. Hãy thử lại.')}},18000)
 }
 usePackets(p=>{
  if(!rid.current||p.rid!==rid.current)return
  if(p.kind==='commandDetail'&&p.item===row.id&&p.thread===thread&&p.project===project)show(p.detail)
  else if(p.kind==='error')warn(p.message)
  else return
  loading(false);clearTimeout(time.current);rid.current=''
 })
 useEffect(()=>{load();return()=>{clearTimeout(time.current);rid.current=''}},[row.id,row.state,thread,project])
 const state=detail?.state||row.state||'',code=detail?.exitCode??row.exitCode
 const heading=command?'Chi tiết lệnh':row.kind==='file'?'Tệp thay đổi':row.kind==='web'?'Tìm trên web':'Hoạt động công cụ'
 return <Sheet title={heading} icon={<Icon item={row}/>} close={close} wide>
  <div className="activity-inspect">
   <div className="act-meta"><span className={failed({...row,state,exitCode:code})?'bad':''}>{stateNames[state]||'Codex'}</span>
    {row.time>0&&<span>{clock(row.time)}</span>}{(detail?.durationMs??row.durationMs)!=null&&<span>{duration(detail?.durationMs??row.durationMs)}</span>}
    {code!=null&&<span>Mã thoát {code}</span>}
    {command&&<IconButton label="Tải lại kết quả" disabled={busy} onClick={load}><RefreshCw className={busy?'spin':''}/></IconButton>}
   </div>
   {detail?.folder&&<div className="act-folder">{detail.folder}</div>}
   <Snippet label={command?'Lệnh':heading} content={detail?.command||row.text||row.label||'Codex'}/>
   {busy&&!detail&&<Loader text="Đang lấy kết quả từ PC…"/>}
   {error&&<ErrorBox text={error} action={load}/>}
   {detail?.output?<Snippet label="Kết quả" content={detail.output}/>:detail&&!busy&&<p>{state==='inProgress'?'Lệnh đang chạy. Kết quả sẽ cập nhật khi lệnh kết thúc.':'Lệnh không có đầu ra được lưu.'}</p>}
   {detail?.cut&&<p>Đã thu gọn nội dung dài. Xem toàn bộ trong cửa sổ Codex trên PC.</p>}
  </div>
 </Sheet>
}
