import {useEffect,useRef,useState,type KeyboardEvent,type RefObject} from 'react'
import {AlarmClock,ArrowUpRight,AtSign,Blocks,BookOpen,Brain,CalendarClock,CheckCheck,File,FileSearch,Folder,FolderOpen,
 ImagePlus,ListChecks,LoaderCircle,Plug,RefreshCw,Search,SlidersHorizontal,SquarePen,WandSparkles,X,Zap,type LucideIcon} from 'lucide-react'
import {mobile,senderForPc,uid,usePackets} from './link'
import './composer-menu.css'

type Group='files'|'skills'|'apps'
type Tab=Group|'all'
type Category='file'|'folder'|'skill'|'app'|'plugin'
type Hint={key:string;kind:Category;label:string;detail:string;token:string}
export type Binding=Pick<Hint,'key'|'kind'|'token'>
type Command={name:string;title:string;icon:LucideIcon;insert?:string;group?:Group}
const commands:Command[]=[
 {name:'plan',title:'Lập kế hoạch',icon:ListChecks,insert:'Lập kế hoạch theo từng bước cho yêu cầu sau. Chưa thực hiện thay đổi.\n\n'},
 {name:'review',title:'Rà soát thay đổi',icon:FileSearch,insert:'Rà soát các thay đổi hiện tại, nêu lỗi, vị trí và rủi ro hồi quy. Chưa sửa tệp.'},
 {name:'model',title:'Chọn mô hình Codex',icon:SlidersHorizontal},
 {name:'effort',title:'Chọn mức suy luận',icon:Brain},
 {name:'fast',title:'Chọn tốc độ',icon:Zap},
 {name:'files',title:'Chọn tệp hoặc thư mục',icon:Folder,group:'files'},
 {name:'skills',title:'Chọn kỹ năng Codex',icon:WandSparkles,group:'skills'},
 {name:'apps',title:'Chọn ứng dụng và tiện ích',icon:Blocks,group:'apps'},
 {name:'test',title:'Kiểm tra dự án',icon:CheckCheck,insert:'Chạy các bài kiểm tra phù hợp với dự án và báo lại kết quả. Nếu có lỗi, hãy nêu nguyên nhân và cách tái hiện.'},
 {name:'explain',title:'Giải thích mã nguồn',icon:BookOpen,insert:'Giải thích cách hoạt động và các điểm cần lưu ý của '},
 {name:'schedule',title:'Hẹn gửi tin nhắn',icon:AlarmClock},
 {name:'agenda',title:'Xem các tin nhắn đã hẹn',icon:CalendarClock},
 {name:'find',title:'Tìm trong hội thoại',icon:Search},
 {name:'image',title:'Đính kèm ảnh',icon:ImagePlus},
 {name:'project',title:'Chọn dự án',icon:FolderOpen},
 {name:'new',title:'Mở hội thoại mới',icon:SquarePen}
]
const tabs:[Tab,string][]=[['all','Tất cả'],['files','Tệp'],['skills','Kỹ năng'],['apps','Ứng dụng']]
const symbols:Record<Category,LucideIcon>={file:File,folder:Folder,skill:WandSparkles,app:Blocks,plugin:Plug}
const norm=(s:string)=>s.normalize('NFD').toLowerCase().replace(/\p{M}/gu,'').replaceAll('đ','d')
const groups:Group[]=['files','skills','apps']
type Trigger={from:number;to:number;query:string;prefix:string;value:string;scope:string}
function match(value:string,at:number,scope:string):Trigger|undefined{
 const before=value.slice(0,at)
 const found=/(?:^|[\s(])(@(?:"[^"\n]{0,180}|[^\s@"<>]{0,180})|\/[\p{L}\p{M}0-9_-]{0,54})$/u.exec(before)
 if(!found)return
 const word=found[1]
 return {from:at-word.length,to:at,query:word.slice(1).replace(/^"/,''),prefix:word[0],value,scope}
}
function contains(text:string,token:string){
 let from=0
 while(from<text.length){
  const at=text.indexOf(token,from)
  if(at<0)return false
  if(!/[\p{L}\p{N}_$]/u.test(text[at-1]||'')&&!/[\p{L}\p{N}_:-]/u.test(text[at+token.length]||''))return true
  from=at+token.length
 }
 return false
}
// Draft bindings remain in process like Android draft text. Opaque keys do
// not contain local skill paths, app credentials or file contents.
const bindings=new Map<string,Binding[]>()
export function forgetMentions(host:string){
 for(const key of bindings.keys())if(key.startsWith('draft:'+host+':'))bindings.delete(key)
}
function keep(key:string,refs:Binding[]){
 if(refs.length)bindings.set(key,refs)
 else bindings.delete(key)
}
interface Props {
 box:RefObject<HTMLTextAreaElement|null>;text:string;edit:(value:string)=>void;scope:string;project:string;pc?:string
 enabled:boolean;allowed:boolean;supported:boolean;allowedCommand:(name:string)=>boolean
 execute:(name:string)=>void;warn:(text:string)=>void
}
export function useComposerMenu({box,text,edit,scope,project,pc,enabled,allowed,supported,allowedCommand,execute,warn}:Props){
 const [anchor,point]=useState<Trigger>()
 const [tab,filter]=useState<Tab>('all')
 const [index,highlight]=useState(0)
 const [reload,again]=useState(0)
 const refreshPending=useRef(false)
 const [responses,display]=useState<Partial<Record<Group,Hint[]|null>>>({})
 const pending=useRef(new Map<string,Group>())
 const pane=useRef<HTMLDivElement>(null)
 const lastCaret=useRef<{scope:string;value:string;at:number}|undefined>(undefined)
 const replacing=useRef<{scope:string;value:string}|undefined>(undefined)
 const currentTrigger=useRef<Trigger|undefined>(undefined)
 const active=enabled&&anchor?.scope===scope&&anchor.value===text?anchor:undefined
 const prefix=active?.prefix,query=active?.query||''
 const send=senderForPc(pc)
 const current=(value:string)=> (bindings.get(scope)||[]).filter(item=>contains(value,item.token))
 const close=()=>{currentTrigger.current=undefined;point(undefined);highlight(0);pending.current.clear();refreshPending.current=false}
 function locate(node:HTMLTextAreaElement,explicit=false){
   // React can dispatch a select for the old slash text during the same
   // keydown that replaces it. Wait for the controlled value and caret.
   if(!explicit&&replacing.current?.scope===scope)return
   if(node.selectionStart!==node.selectionEnd){lastCaret.current=undefined;close();return}
   const {value,selectionStart:at}=node,old=lastCaret.current
   if(!explicit&&old&&old.scope===scope&&old.value===value&&old.at===at)return
   lastCaret.current={scope,value,at}
   const next=match(node.value,node.selectionStart,scope)
   if(!next){close();return}
   const previous=currentTrigger.current
   if(next.prefix!==previous?.prefix||next.from!==previous.from||next.scope!==previous.scope)filter('all')
   currentTrigger.current=next;point(next)
 }
 function update(node:HTMLTextAreaElement,deferSuggestions:boolean){
  replacing.current=undefined
  keep(scope,current(node.value));edit(node.value)
  // Android keyboards can keep the entire last word under composition,
  // including after the user pauses. Keep accepting input without choosing it.
  if(deferSuggestions){lastCaret.current=undefined;close()}else locate(node,true)
 }
 function replace(from:number,to:number,word:string,focus=true,group?:Tab){
   const after=text.slice(to)
   const gap=word&&!group&&!/\s$/.test(word)&&!(/^\s/.test(after))?' ':''
   const before=text.slice(0,from)+word+gap
   const next=before+after
   if(next.length>24000){warn('Tin nhắn sẽ vượt quá 24.000 ký tự. Hãy rút gọn rồi chọn lại.');return false}
   // Finalize any composing span before replacing the selected text. Otherwise
   // the next Android keystroke can bring the old filter back into the draft.
   if(mobile&&box.current===document.activeElement)box.current?.blur()
   close();edit(next);keep(scope,current(next))
   lastCaret.current={scope,value:next,at:before.length}
   if(group){filter(group);currentTrigger.current=match(next,before.length,scope);point(currentTrigger.current)}
   const replacement=focus?{scope,value:next}:undefined
   replacing.current=replacement
   if(focus)requestAnimationFrame(()=>{
    if(replacing.current!==replacement)return
    replacing.current=undefined
    const field=box.current
    if(!field||field.value!==next)return
    field.focus({preventScroll:true});field.setSelectionRange(before.length,before.length)
   })
   return true
 }
 function begin(symbol:'/'|'@'){
   const at=box.current?.selectionStart??text.length
   const space=at>0&&!/\s/.test(text[at-1])?' ':''
   replace(at,box.current?.selectionEnd??at,space+symbol,true,'all')
 }
 useEffect(()=>{if(!enabled||anchor&&anchor.scope!==scope)close()},[scope,enabled])
 useEffect(()=>{
   if(!prefix)return
   const outside=(e:PointerEvent)=>{if(e.target!==box.current&&!pane.current?.contains(e.target as Node))close()}
   document.addEventListener('pointerdown',outside,true)
   return()=>document.removeEventListener('pointerdown',outside,true)
 },[prefix])
 useEffect(()=>{
   highlight(0);display({});pending.current.clear()
   if(prefix!=='@'||!allowed||!supported)return
   const sources=tab==='all'?groups:[tab]
   const timer=window.setTimeout(()=>{
     const refresh=refreshPending.current
     refreshPending.current=false
     for(const source of sources){
       const rid=uid()
       pending.current.set(rid,source)
       send('composerHints',{rid,source,query,project,...(refresh?{refresh:true}:{})})
     }
   },query?155:25)
   const deadline=window.setTimeout(()=>{
     const missed=[...pending.current.values()];pending.current.clear()
     if(missed.length)display(old=>({...old,...Object.fromEntries(missed.map(key=>[key,null]))}))
   },18000)
   return()=>{window.clearTimeout(timer);window.clearTimeout(deadline);pending.current.clear()}
 },[prefix,query,tab,scope,allowed,supported,reload])
 usePackets(m=>{
   if(!active||!pending.current.has(m.rid)||!['composerHints','error'].includes(m.kind))return
   const group=pending.current.get(m.rid)!
   if(m.kind==='composerHints'&&(m.project!==project||m.source!==group))return
   pending.current.delete(m.rid)
   const items:Hint[]|null=m.kind==='error'||!Array.isArray(m.items)?null:m.items.slice(0,40).filter((r:Hint)=>
    r&&Object.hasOwn(symbols,r.kind)&&[r.label,r.detail,r.token,r.key].every(v=>typeof v==='string'&&v.length<=460)&&r.token&&!/[\r\n]/.test(r.token))
   display(old=>({...old,[group]:items}))
 })
 const key=norm(query)
 const matches=prefix==='/'?commands.filter(c=>allowedCommand(c.name)&&(!query||norm(c.name+' '+c.title).includes(key))):[]
 const sources=tab==='all'?groups:[tab]
 const waiting=sources.some(k=>responses[k]===undefined)
 const failed=sources.some(k=>responses[k]===null)
 const byGroup=prefix==='@'&&allowed&&supported?sources.map(k=>responses[k]||[]):[]
 const hints=Array.from({length:40},(_,i)=>byGroup.map(rows=>rows[i]).filter(Boolean)).flat()
 const count=prefix==='/'?matches.length:hints.length
 const selected=Math.min(index,Math.max(0,count-1))
 function pick(i:number){
   if(!active)return
   if(prefix==='/'){
     const c=matches[i];if(!c)return
     if(c.group){replace(active.from,active.to,'@',true,c.group);return}
     if(!replace(active.from,active.to,c.insert||'',!!c.insert))return
     if(!c.insert)execute(c.name)
   }else{
     const item=hints[i];if(!item)return
     const bind=['skill','app','plugin'].includes(item.kind)
     const refs=current(text).filter(r=>r.key!==item.key)
     if(bind&&refs.length>=8){warn('Mỗi tin nhắn có thể chọn tối đa 8 kỹ năng và ứng dụng.');return}
     if(bind&&refs.some(r=>r.token===item.token)){warn('Hai mục có cùng tên gọi. Hãy dùng từng mục trong một tin riêng.');return}
     if(!replace(active.from,active.to,item.token))return
     if(bind)keep(scope,[...refs,{key:item.key,kind:item.kind,token:item.token}])
   }
 }
 function keyDown(e:KeyboardEvent<HTMLTextAreaElement>){
   if(!active||e.nativeEvent.isComposing||e.keyCode===229||e.shiftKey||e.ctrlKey||e.metaKey||e.altKey)return false
   if(e.key==='Escape'){e.preventDefault();e.stopPropagation();close();return true}
   if(!count)return false
   if(e.key==='ArrowDown'||e.key==='ArrowUp'){
    e.preventDefault();highlight((selected+(e.key==='ArrowUp'?-1:1)+count)%count);return true
   }
   if(e.key==='Enter'||e.key==='Tab'){e.preventDefault();pick(selected);return true}
   return false
 }
 useEffect(()=>{pane.current?.querySelector('[aria-selected=true]')?.scrollIntoView({block:'nearest'})},[selected,prefix,query,tab])
 function option(i:number,name:string,label:string,detail:string,Icon:LucideIcon,kind:string,tag:string){
   return <button type="button" role="option" key={name} aria-selected={i===selected} id={'hint-'+i}
    onClick={()=>pick(i)} onMouseDown={e=>e.preventDefault()} className={'hint-option '+kind}>
    <i><Icon/></i><span><b>{label}</b><small>{detail}</small></span>{tag?<em>{tag}</em>:<ArrowUpRight/>}
   </button>
 }
 const empty=prefix==='/'?'Không có lệnh phù hợp':!supported?'Cập nhật Umi Link trên PC để dùng @.':
  !allowed?'Cần bật Toàn quyền Codex cho điện thoại trong mục Thiết bị trên PC.':
  waiting?'Đang tìm trên PC…':failed?'Chưa lấy được danh sách từ PC.':query?'Không tìm thấy mục phù hợp.':
  tab==='apps'?'Chưa có ứng dụng hoặc tiện ích được bật.':tab==='skills'?'Chưa có kỹ năng được bật.':'Không tìm thấy tệp hoặc thư mục.'
 const menu=active?<div className="composer-menu" ref={pane} onMouseDown={e=>e.preventDefault()}>
  <div className="hint-head">
   {prefix==='/'?<strong>Lệnh nhanh</strong>:<div className="hint-tabs" role="group" aria-label="Nguồn gợi ý">
    {tabs.map(([id,name])=><button type="button" key={id} aria-pressed={tab===id} onClick={()=>filter(id)}>{name}</button>)}
   </div>}
   {prefix==='@'&&allowed&&supported&&!waiting&&<button type="button" aria-label="Tải lại gợi ý" className="hint-icon" onClick={()=>{refreshPending.current=true;again(n=>n+1)}}><RefreshCw/></button>}
   <button type="button" aria-label="Đóng gợi ý" className="hint-icon" onClick={close}><X/></button>
  </div>
  <div className="hint-list scroll" role="listbox" id="composer-hints" aria-label={prefix==='/'?'Lệnh nhanh':'Gợi ý từ PC'}>
   {prefix==='/'?matches.map((c,i)=>option(i,c.name,'/'+c.name,c.title,c.icon,'command',c.insert?'Mẫu':'')):
    hints.map((h,i)=>option(i,h.key,h.label,h.detail,symbols[h.kind],h.kind,h.kind==='skill'?'Kỹ năng':h.kind==='app'?'Ứng dụng':h.kind==='plugin'?'Tiện ích':''))}
   {!count&&<div className="hint-empty" role="status">{prefix==='@'&&allowed&&supported&&waiting?<LoaderCircle className="spin"/>:<AtSign/>}{empty}</div>}
  </div>
 </div>:null
 return {menu,locate,update,begin,keyDown,close,active:!!active,option:active&&count?'hint-'+selected:undefined,
   selected:()=>current(text),restore:(items:Binding[])=>keep(scope,items),clear:()=>keep(scope,[])}
}
