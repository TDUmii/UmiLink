import {useEffect,useMemo,useRef,useState} from 'react'
import {Archive,ChevronDown,ChevronRight,Clock3,FolderClosed,FolderOpen,FolderTree,Layers,LoaderCircle,MessageSquare,Pin,Plus,RefreshCw,Search,SquarePen,Usb,Wifi,X} from 'lucide-react'
import {ago,mobile,ms,send,transport,uid,usePackets,type State,type LibraryEntry,type LibraryGroup,type ThreadSection,type Phone} from './link'
import {Button,ErrorBox,IconButton,Loader} from './Shared'
import type {ThreadActions} from './ThreadActions'

type Page='projects'|'recent'|'archive'
type LibraryData={groups:LibraryGroup[];sections:ThreadSection[];rows:LibraryEntry[]}
const empty:LibraryData={groups:[],sections:[],rows:[]}
const accentless=(s:string)=>s.toLocaleLowerCase('vi-VN').normalize('NFD').replace(/\p{M}/gu,'').replaceAll('đ','d')
function byId<T extends {id:string}>(a:T[],b:T[]){return Array.from(new Map([...a,...b].map(x=>[x.id,x])).values())}
const modes=[['projects','Dự án',FolderTree],['recent','Gần đây',Clock3],['archive','Lưu trữ',Archive]] as const
interface Props {
 state:State;phone?:Phone;visible:boolean;show:boolean;current:string;project:string;connection:()=>void;
 actions:ThreadActions;create:(project?:string)=>void;onRows:(rows:LibraryEntry[])=>void
}
export function Library({state,phone,visible,show,current,project,connection,actions,create,onRows}:Props){
 const [page,navigate]=useState<Page>('projects'),[query,search]=useState('')
 const [live,setLive]=useState<LibraryData>(empty),[archive,setArchive]=useState<LibraryData>(empty)
 const [loading,setLoading]=useState(false),[error,warn]=useState('')
 const [expanded,expand]=useState<Record<string,boolean>>({})
 const [limits,limit]=useState<Record<string,number>>({})
 const [showEmpty,emptyFolders]=useState(false)
 const scroll=useRef<HTMLDivElement>(null),request=useRef(''),pending=useRef<LibraryData>(empty)
 const since=useRef(0),refresh=useRef(0),started=useRef(false),seen=useRef(new Set<string>())
 const ready=state.status==='ready',archived=page==='archive',data=archived?archive:live
 const items=useMemo(()=>{
  const map=new Map<string,LibraryEntry[]>()
  for(const row of data.rows){let a=map.get(row.group);if(!a)map.set(row.group,a=[]);a.push(row)}
  for(const a of map.values())a.sort((a,b)=>a.position-b.position||b.updated-a.updated)
  return map
 },[data])
 const titles=useMemo(()=>new Map([...data.groups.map(g=>[g.id,g.name] as const),['other','Không thuộc dự án']]),[data])
 const filter=accentless(query.trim()),matches=(entry:LibraryEntry)=>!filter||accentless(entry.title+' '+(titles.get(entry.group)||'')+' '+entry.sectionName).includes(filter)
 const rows=data.rows.filter(matches)
 const active=new Set([...state.active.map(a=>a.thread),...(state.desktopActive||[])]),waiting=new Set(state.pending.map(a=>a.thread))
 const onPC=(t:LibraryEntry)=>t.pinned||t.sectionName.toLowerCase()==='pinned'
 const pinned=rows.filter(t=>actions.pins.has(t.id)).sort(actions.pins.compare)
 const desktopPins=rows.filter(t=>onPC(t)&&!actions.pins.has(t.id)),running=rows.filter(t=>active.has(t.id))
 const groups=data.groups.filter(g=>items.has(g.id)||g.pinned)
 const blanks=data.groups.filter(g=>!items.has(g.id)&&!g.pinned)
 const batch=(cursor='')=>{
   if(!ready||!visible)return
   if(!cursor){warn('');pending.current=empty;seen.current.clear();since.current=Date.now()}
   seen.current.add(cursor);setLoading(true);const rid=request.current=uid()
   send('library',{archived,rid,cursor})
   clearTimeout(refresh.current)
   refresh.current=window.setTimeout(()=>{if(request.current===rid){setLoading(false);warn('Chưa nhận được danh sách. Hãy thử tải lại.')}},22000)
 }
 useEffect(()=>{
   if(!visible||!ready)return
   batch()
   const timer=window.setInterval(()=>{if(showing.current&&!archived&&!document.hidden&&!request.current&&Date.now()-since.current>14000)batch()},15000)
   return()=>{clearInterval(timer);clearTimeout(refresh.current);request.current=''}
 },[ready,visible,archived,state.revision])
 const showing=useRef(show);showing.current=show
 useEffect(()=>{if(visible&&show&&ready&&!request.current&&Date.now()-since.current>3500)batch()},[show])
 useEffect(()=>{if(scroll.current)scroll.current.scrollTop=0},[page,query])
 usePackets(p=>{
   if(p.kind==='threadListChanged'){
     window.clearTimeout(refreshing.current)
     refreshing.current=window.setTimeout(()=>{if(ready&&visible&&showing.current)batch()},180)
     return
   }
   if(p.kind==='threadChanged'){
     const remove=(v:LibraryData)=>({...v,rows:v.rows.filter(row=>row.id!==p.thread)})
     setLive(remove);setArchive(remove);pending.current=remove(pending.current)
     request.current='';clearTimeout(refresh.current);setLoading(false)
     window.clearTimeout(refreshing.current)
     if(!p.batch)refreshing.current=window.setTimeout(()=>{if(showing.current)batch()},360)
     return
   }
   if((p.kind==='changed'||p.kind==='done')&&ready&&visible&&!archived){
     window.clearTimeout(refreshing.current);refreshing.current=window.setTimeout(()=>{if(showing.current&&!request.current)batch()},440);return
   }
   if(!request.current||p.rid!==request.current)return
   if(p.kind==='error'){clearTimeout(refresh.current);warn(p.message);request.current='';setLoading(false);return}
   if(p.kind!=='library'||p.archived!==archived||p.revision!==state.revision)return
   const a=pending.current
   const incoming=pending.current={groups:byId<LibraryGroup>(a.groups,p.groups),sections:byId<ThreadSection>(a.sections,p.sections),rows:byId<LibraryEntry>(a.rows,p.rows)}
   if(p.cursor&&!seen.current.has(p.cursor)){
      if(!data.rows.length)(archived?setArchive:setLive)(incoming)
      batch(p.cursor);return
   }
   clearTimeout(refresh.current);request.current='';setLoading(false)
   ;(archived?setArchive:setLive)(incoming)
   if(!archived){
     onRows(incoming.rows)
     if(!started.current){
       const newest=incoming.rows[0],locked=incoming.groups.find(g=>g.project===project&&incoming.rows.some(t=>t.group===g.id))
       const initial:Record<string,boolean>={}
       if(newest)initial[newest.group]=true
       if(locked)initial[locked.id]=true
       for(const g of incoming.groups)if(g.pinned)initial[g.id]=true
       expand(initial);started.current=true
     }
   }
 })
 const refreshing=useRef(0)
 useEffect(()=>()=>{clearTimeout(refreshing.current);clearTimeout(refresh.current)},[])
 const row=(t:LibraryEntry,detail=false)=>{
   const isActive=active.has(t.id),message=waiting.has(t.id)
   return <button key={t.id} className={'lib-entry '+(t.id===current?'selected':'')+(message?' needs-reply':'')} {...actions.bind(t)}>
     <span className="lib-mark">{actions.mark(t.id)||(isActive?<LoaderCircle aria-label="Đang chạy" className="spin"/>:!t.archived&&actions.pins.has(t.id)?<Pin aria-label="Đã ghim" className="pinned-local"/>:onPC(t)?<Pin/>:t.own?<MessageSquare/>:<i/>)}</span>
     <span className="lib-copy"><span>{t.title}</span>{(detail||message||isActive)&&<small>{message?'Chờ trả lời':isActive?'Đang chạy':titles.get(t.group)||t.sectionName}</small>}</span>
     <time>{ago(t.updated)}</time>
   </button>
 }
 function group(g:LibraryGroup,entries:LibraryEntry[],custom=false,detail=false){
   const open=expanded[g.id]??(g.pinned||custom),count=limits[g.id]||6
   return <section className={'lib-group '+(open?'open':'')} key={g.id}>
    <div className="lib-group-top">
     <button className="lib-toggle" aria-expanded={!!open} onClick={()=>expand(s=>({...s,[g.id]:!open}))}>
      {open?<ChevronDown/>:<ChevronRight/>}
      <span className={'folder-symbol '+(custom?'special':'')}>{g.id==='local-pins'?<Pin className="pinned-local"/>:g.id==='pinned'?<Pin/>:custom?<Layers/>:g.pinned?<Pin/>:open?<FolderOpen/>:<FolderClosed/>}</span>
      <b>{g.name}</b><small>{entries.length}</small>
     </button>
     {g.project&&!actions.multi&&<IconButton label={'Trò chuyện mới trong '+g.name} onClick={()=>create(g.project)}><Plus/></IconButton>}
    </div>
    {open&&<div className="lib-branch">
      {entries.slice(0,count).map(t=>row(t,detail))}
      {!entries.length&&<span className="lib-blank">Chưa có hội thoại</span>}
      {entries.length>count&&<button className="lib-more" onClick={()=>limit(v=>({...v,[g.id]:count+20}))}>Xem thêm {Math.min(entries.length-count,20)} hội thoại<ChevronDown/></button>}
    </div>}
   </section>
 }
 function cluster(id:string,name:string,entries:LibraryEntry[]){
    return group({id,name,project:'',pinned:false},entries,true,true)
 }
 const sections=byId<ThreadSection>(data.sections,rows.filter(t=>t.section).map(t=>({id:t.section,name:t.sectionName})))
 const other=items.get('other')
 const nothing=!rows.length&&!loading&&!error
 const foundFolders=filter&&page==='projects'?data.groups.filter(g=>accentless(g.name).includes(filter)&&!items.has(g.id)):[]
 return <div hidden={!show&&!mobile} className="thread-pane library-pane">
  {!mobile&&<div className="thread-heading"><h1>Hội thoại</h1>
   {phone&&<button className="network-badge" onClick={connection}>{phone.via==='usb'?<Usb/>:<Wifi/>}{transport(phone.via)}{phone.stats?.rtt!=null?' · '+ms(phone.stats.rtt)+' ms':''}</button>}
   <IconButton label="Trò chuyện mới" className="new-chat" onClick={()=>create()} disabled={!ready}><SquarePen/></IconButton>
  </div>}
  <div className="search-row"><Search/><input type="search" value={query} placeholder={archived?'Tìm trong kho lưu trữ':'Tìm hội thoại, dự án…'} aria-label="Tìm hội thoại, dự án" onChange={e=>search(e.target.value)}/>
    {query?<IconButton label="Xóa tìm kiếm" onClick={()=>search('')}><X/></IconButton>:<IconButton label="Làm mới thanh bên" disabled={loading||!ready} onClick={()=>batch()}><RefreshCw className={loading?'spin':''}/></IconButton>}
  </div>
  {actions.toolbar(rows)}
  {!actions.multi&&<div className="library-tabs">{modes.map(([id,label,Icon])=><button key={id} aria-pressed={page===id} onClick={()=>{navigate(id);search('')}}><Icon/>{label}</button>)}</div>}
  <div className="thread-list library-list scroll" ref={scroll}>
   {error||state.status==='error'?<ErrorBox text={error||state.error} action={()=>batch()}/>:null}
   {(!ready&&state.status!=='error'||loading&&!data.rows.length)&&<Loader text="Đang tải thanh bên…"/>}
   {page==='projects'&&!filter?<>
     {running.length>0&&cluster('running','Đang chạy',running)}
     {pinned.length>0&&cluster('local-pins','Đã ghim',pinned)}
     {desktopPins.length>0&&cluster('pinned','Ghim từ Codex',desktopPins)}
     {sections.filter(s=>s.name.toLowerCase()!=='pinned'&&rows.some(t=>t.section===s.id)).map(s=>cluster('section-'+s.id,s.name,rows.filter(t=>t.section===s.id)))}
     {groups.length>0&&<div className="lib-label">Dự án<span>{groups.length}</span><button className="tree-toggle" onClick={()=>expand(groups.some(g=>expanded[g.id])?{}:Object.fromEntries(groups.map(g=>[g.id,true])))}>{groups.some(g=>expanded[g.id])?'Thu gọn':'Mở tất cả'}</button></div>}
     {groups.map(g=>group(g,items.get(g.id)||[]))}
     {blanks.length>0&&<><button className="lib-more other-folders" aria-expanded={showEmpty} onClick={()=>emptyFolders(!showEmpty)}>
        {showEmpty?<ChevronDown/>:<ChevronRight/>}Dự án chưa có hội thoại <small>{blanks.length}</small></button>
        {showEmpty&&blanks.map(g=>group(g,[]))}</>}
     {other?.length?group({id:'other',project:'',pinned:false,name:'Không thuộc dự án'},other):null}
   </>:<>
     {(rows.length>0||filter)&&<div className="lib-label">{filter?'Kết quả':archived?'Đã lưu trữ':'Mới cập nhật'}<span>{rows.length}</span></div>}
     {rows.map(t=>row(t,true))}
     {foundFolders.map(g=>group(g,[]))}
   </>}
   {nothing&&!foundFolders.length&&ready&&(filter||page!=='projects'||!data.groups.length)&&<div className="list-empty"><MessageSquare/><b>{filter?'Không có kết quả':archived?'Kho lưu trữ trống':'Chưa có hội thoại'}</b>
     {filter?<p>Thử từ khóa khác hoặc bỏ dấu tiếng Việt.</p>:!archived&&<Button className="primary" onClick={()=>create()}>Trò chuyện mới</Button>}</div>}
  </div>
 </div>
}
