import {useEffect,useState} from 'react'
import {createPortal} from 'react-dom'
import {AudioLines,CassetteTape,Check,Disc3,LayoutGrid,Leaf,MonitorDot,Music2,Pause,ScreenShare,Type} from 'lucide-react'
import {Button,GroupTitle,Row,Sheet,Switch} from './Shared'
import {musicNames,type Board,type MusicStyle} from './deskGrid'
import type {MonitorOptions} from './link'

export type Track={state:'idle'|'unavailable'|'paused'|'playing';title:string;artist:string;position?:number;duration?:number;at:number}
export function cleanTrack(input:unknown):Track|undefined{
 if(!input||typeof input!=='object')return
 const {state,title,artist,position,duration}=input as Track
 if(!['idle','unavailable','playing','paused'].includes(state))return
 const timed=typeof duration==='number'&&typeof position==='number'&&Number.isInteger(duration)&&Number.isInteger(position)&&duration>0&&duration<=604800&&position>=0&&position<=duration
 const label=(v:unknown)=>typeof v==='string'?v.slice(0,160).trim():''
 return {state,title:label(title),artist:label(artist),at:Date.now(),...(timed?{position,duration}:{})}
}
const minute=(s:number)=>Math.floor(s/60)+':'+String(s%60).padStart(2,'0')
const icon={vinyl:Disc3,tape:CassetteTape,bars:AudioLines,type:Type}
function Artwork({style}:{style:MusicStyle}){
 return <span className={'music-art music-'+style} aria-hidden>
  {style==='vinyl'?<><i className="record"><i/></i><i className="tonearm"/></>:
   style==='tape'?<span className="cassette"><i/><b/><i/></span>:
   style==='bars'?<span className="music-columns">{[24,46,71,44,84,60,96,74,50,33,53,30,16].map((height,i)=>
    <i key={i} style={{height:height+'%',animationDelay:-(i%5)*.21+'s'}}/>)}</span>:<Music2/>}
 </span>
}
export function MusicCard({style,song,now,options,late,open,choose}:{style:MusicStyle;song?:Track;now:number;options?:MonitorOptions;late?:boolean;open?:()=>void;choose?:(style:MusicStyle)=>boolean}){
 const [details,expand]=useState(false),[failed,mark]=useState(false)
 const live=!late&&options?.music!==false&&!!song?.title&&(song.state==='playing'||song.state==='paused')
 useEffect(()=>{if(!live)expand(false)},[live])
 const playing=live&&song.state==='playing'
 const title=live?song.title:late?'Đang kết nối lại':options&&options.music===undefined?'Cần cập nhật PC':
  options?.musicLocal===false?'Dùng Wi-Fi nội bộ hoặc USB':options?.audio===false?'Cần quyền Âm thanh PC':
  options?.music===false?'PC đang ẩn bài phát':song?.state==='unavailable'?'Chưa đọc được bài phát':song?'Chưa có bài phát':'Đang tìm bài phát…'
 const artist=live?song.artist:options?.music===false?'Xem cài đặt chia sẻ trên PC':options&&options.music===undefined?'Cập nhật Umi Link trên Windows':'Mở ứng dụng nghe nhạc trên PC'
 const duration=live?song.duration:undefined
 const pos=live&&duration&&song.position!=null?Math.min(duration,song.position+(playing?Math.max(0,Math.floor((now-song.at)/1000)):0)):undefined
 const state=playing?'Đang phát':live?'Tạm dừng':'Nhạc trên PC'
 const portal=details&&choose&&live?document.querySelector('.phone-shell'):null
 return <><button type="button" className={'music-card show-'+style+(playing?' playing':'')+(live?'':' idle')}
   onClick={choose&&live?()=>expand(true):open} title={[title,artist].filter(Boolean).join(' · ')} aria-label={[state,title,artist,'Đổi kiểu hiển thị nhạc'].filter(Boolean).join(' · ')}>
  <Artwork style={style}/>
  <span className="music-copy">
    <span className="music-kicker">{live&&!playing?<Pause/>:<Music2/>}{state}</span>
    <strong dir="auto">{title}</strong>
    {artist&&<span className="music-artist" dir="auto">{artist}</span>}
    {pos!=null&&duration!=null&&<span className="music-time"><span>{minute(pos)}</span><span className="music-track"><i style={{width:(100*pos/duration)+'%'}}/></span><span>{minute(duration)}</span></span>}
  </span>
 </button>
 {portal&&choose&&createPortal(<Sheet title={state} close={()=>expand(false)} icon={<Music2/>}>
   <div className="song-details"><strong dir="auto">{title}</strong>{artist&&<p dir="auto">{artist}</p>}
    {pos!=null&&duration!=null&&<span>{minute(pos)} / {minute(duration)}</span>}
   </div>
   <GroupTitle>Kiểu hiển thị nhạc</GroupTitle>
   <MusicChoices style={style} set={s=>mark(!choose(s))}/>
   {failed&&<p role="alert">Chưa lưu được kiểu hiển thị.</p>}
   <Button className="full" onClick={()=>{expand(false);open?.()}}><LayoutGrid/>Cài đặt Theo dõi PC</Button>
 </Sheet>,portal)}
 </>
}
export function MusicChoices({style,set}:{style:MusicStyle;set:(s:MusicStyle)=>void}){
 return <div className="music-choices">{(Object.keys(musicNames) as MusicStyle[]).map(key=>{
  const Icon=icon[key]
  return <button key={key} type="button" aria-pressed={style===key} onClick={()=>set(key)}><Icon/>{musicNames[key]}{style===key&&<Check/>}</button>
 })}</div>
}
type Config={board:Board;save:(b:Board)=>boolean;close:()=>void;edit:()=>void}
export function MonitorSettings({board,save,close,edit}:Config){
 const [error,mark]=useState(false)
 const change=(patch:Partial<Board>)=>mark(!save({...board,...patch}))
 return <Sheet title="Theo dõi PC" icon={<MonitorDot/>} close={close}>
   <Row icon={<Leaf/>} color="green" title="Tiết kiệm pin" sub="Cập nhật mỗi 4 giây, giảm chuyển động và tạm tắt ưu tiên độ trễ thấp của Wi-Fi."
    end={<Switch label="Tiết kiệm pin" value={board.saving} set={saving=>change({saving})}/>}/>
   {board.saving&&<Row icon={<ScreenShare/>} title="Giữ sáng khi toàn màn hình" sub="Nếu tắt, màn hình ngủ theo hẹn giờ của Android."
    end={<Switch label="Giữ sáng khi toàn màn hình" value={board.keepAwake} set={keepAwake=>change({keepAwake})}/>}/>}
   <GroupTitle>Kiểu hiển thị nhạc</GroupTitle>
   <MusicChoices style={board.style} set={style=>change({style})}/>
   <p className="fine">Hiện tên bài và nghệ sĩ từ Windows khi PC cho phép qua Wi-Fi nội bộ hoặc USB.</p>
   <Button className="primary full arrange-entry" onClick={edit}><LayoutGrid/>Sắp xếp tiện ích</Button>
   {error&&<p role="alert">Chưa lưu được. Kiểm tra dung lượng trống trên điện thoại.</p>}
 </Sheet>
}
