import {useId} from 'react'

export function Landscape({connected=false,small=false}:{connected?:boolean;small?:boolean}){
 const uid=useId().replaceAll(':','')
 const id=(x:string)=>uid+x
 const paint=(x:string)=>'url(#'+id(x)+')'
 const lit=connected?'#70edcf':'#b6a6ff'
 const glow=connected?'#43dbb1':'#a180ff'
 return <svg className={'artwork'+(small?' compact':'')} viewBox="0 0 600 310" aria-hidden="true">
  <defs>
   <radialGradient id={id('air')}><stop stopColor="#8f70ff" stopOpacity=".3"/><stop offset="1" stopColor="#7664e9" stopOpacity="0"/></radialGradient>
   <radialGradient id={id('shine')}><stop stopColor={glow} stopOpacity=".46"/><stop offset="1" stopColor={glow} stopOpacity="0"/></radialGradient>
   <linearGradient id={id('screen')} x1=".16" y1=".04" x2=".88" y2=".96">
    <stop stopColor="#504486"/><stop offset=".48" stopColor="#292747"/><stop offset="1" stopColor="#1a1b38"/>
   </linearGradient>
   <linearGradient id={id('rim')} x1=".15" y1=".1" x2=".7" y2="1">
    <stop stopColor="#ddd4ff"/><stop offset=".26" stopColor="#9d8ce3"/><stop offset="1" stopColor="#645793"/>
   </linearGradient>
   <linearGradient id={id('base')} x1="0" y1=".2" x2=".6" y2=".9">
    <stop stopColor="#b0a5ea"/><stop offset=".48" stopColor="#8275b6"/><stop offset="1" stopColor="#5b528d"/>
   </linearGradient>
   <linearGradient id={id('glass')} x1=".15" y1="0" x2=".7" y2="1">
    <stop stopColor="#baaeff" stopOpacity=".2"/><stop offset="1" stopColor="#a598fb" stopOpacity="0"/>
   </linearGradient>
   <pattern id={id('grid')} width="54" height="28" patternUnits="userSpaceOnUse">
     <path d="M0 0 54 28 M54 0 0 28" stroke="#9895ed" strokeWidth=".7" opacity=".27"/>
   </pattern>
   <radialGradient id={id('fade')}><stop offset=".25" stopColor="#fff"/><stop offset="1"/></radialGradient>
   <mask id={id('g')}><ellipse cx="309" cy="215" rx="300" ry="102" fill={paint('fade')}/></mask>
   <filter id={id('blur')} x="-.5" y="-.5" width="2" height="2"><feGaussianBlur stdDeviation="5"/></filter>
  </defs>
  <ellipse cx="300" cy="155" rx="310" ry="159" fill={paint('air')}/>
  <path d="M12 90H600V310H12Z" fill={paint('grid')} mask={paint('g')}/>
  {[0,1,2].map(n=><ellipse key={n} cx="312" cy="174" rx={155+n*56} ry={63+n*26} transform="rotate(-9 312 174)" fill="none" stroke="#b1a2ff" strokeWidth=".8" strokeDasharray={n===1?'3 7':'0'} opacity={.17-n*.035}/>)}
  {[[111,58],[342,39],[378,96],[506,69],[532,157],[284,249],[70,169],[227,34],[353,207],[451,266],[167,261],[553,108],[399,49],[310,77]].map(([x,y],i)=>
   <g key={i} transform={'translate('+x+' '+y+')'} opacity={i%2?.8:.54}>
    {i%3===0?<path d="M0-5Q.5-.6 4 0Q.5.6 0 5Q-.5.6-4 0Q-.5-.6 0-5" fill="#d8d0ff"/>:<circle r={i%4===1?1.7:1.15} fill={i%3===2?lit:'#fff'}/>}
   </g>)}
  <ellipse cx="202" cy="214" rx="144" ry="52" fill={paint('air')}/>
  <path d="M87 180 225 227 302 181 177 150Z" fill="#090c21" opacity=".64" filter={paint('blur')} transform="translate(0 19)"/>
  <path d="M93 173 236 221 300 185 300 191Q300 194 294 197L245 225Q237 230 229 227L97 181Q92 179 93 173" fill="#554680" stroke="#8b7ab5" strokeWidth="1.4"/>
  <path d="M96 172 160 140 296 182Q304 184 297 188L244 219Q237 223 230 220L96 176Q90 174 96 172Z" fill={paint('base')} stroke="#cdc4f4" strokeWidth="1.5"/>
  <g transform="matrix(1 .323 -.91 .49 160 151)" fill="#38315c">
   {Array.from({length:4},(_,row)=><g key={row}>{Array.from({length:12},(_,i)=><rect key={i} x={i*10+(row%2?2:0)} y={row*8.2} width="8.4" height="6.5" rx="1.4"/>)}</g>)}
   <rect x="25" y="33" width="66" height="6.4" rx="1.3"/>
   <rect x="39" y="43" width="42" height="13" rx="2.4" fill="#a297d1" stroke="#c7bce8"/>
  </g>
  <g transform="matrix(1 .305 0 1 143 43)">
   <path d="M0 10Q0 0 9 0H148Q156 0 156 9V107Q156 114 150 114H5Q0 114 0 106Z" fill="#211d43" stroke={paint('rim')} strokeWidth="3.5"/>
   <rect x="7.5" y="7.5" width="141" height="97" rx="4.5" fill={paint('screen')} stroke="#51477b"/>
   <path d="M12 8H112L48 104H12Q8 104 8 99V13Q8 8 12 8" fill={paint('glass')}/>
   <circle cx="78" cy="4" r="1.5" fill="#9a91cd"/>
   <ellipse cx="78" cy="60" rx="60" ry="43" fill={paint('air')}/>
   <g fill="none" strokeLinecap="round" strokeLinejoin="round" strokeWidth="6.4">
    <path d="M55 40 71 55 55 70" stroke="#f2efff"/>
    <path d="M78 72H99" stroke={lit}/>
   </g>
  </g>
  <ellipse cx="456" cy="221" rx="92" ry="39" fill={paint('shine')} opacity=".52"/>
  <path d="M411 218 471 242 511 220 450 200Z" fill="#090c21" opacity=".48" filter={paint('blur')}/>
  <g transform="matrix(1 -.31 -.04 1 421 99)">
   <rect x="5" y="3" width="78" height="139" rx="15" fill="#5d518b" stroke="#8d7bb2" strokeWidth="1.6"/>
   <rect width="78" height="139" rx="14" fill="#191833" stroke={paint('rim')} strokeWidth="3.2"/>
   <rect x="5" y="5" width="68" height="129" rx="10" fill={paint('screen')}/>
   <path d="M5 19Q5 5 18 5H57L5 92" fill={paint('glass')}/>
   <rect x="26" y="9" width="26" height="5.5" rx="3" fill="#191932"/>
   <rect x="26" y="126" width="26" height="2.5" rx="1" fill="#b1a4e7"/>
   <path d="M-2 35V50M-2 55V67M81 43V62" stroke="#b2a7e3" strokeWidth="2.5" strokeLinecap="round"/>
   <circle cx="39" cy="69" r="24" fill={paint('shine')}/>
   <g transform="translate(19 48) scale(.32)">
    <path fill="#c0b6ff" d="M26 48C26 36 35 27 47 27H51V67C51 84 61 92 77 91L68 102C43 104 26 90 26 67Z"/>
    <path fill={lit} d="M26 65C29 79 39 85 51 85C64 85 72 77 76 66L81 53C92 51 101 57 98 68L95 77C89 94 76 103 58 103C38 103 25 88 26 65Z"/>
    <path fill="#eefffa" d="M92 13Q94 29 112 33Q94 36 92 53Q89 36 72 33Q89 29 92 13Z"/>
   </g>
  </g>
  <path d="M300 151C343 163 380 164 417 149" stroke={lit} strokeWidth="5" opacity=".34" filter={paint('blur')} fill="none"/>
  <path className="data-line" d="M300 151C343 163 380 164 417 149" stroke={lit} strokeWidth="2" strokeDasharray="4 7" fill="none" strokeLinecap="round"/>
  {[300,417].map((x,i)=><g key={i}><circle cx={x} cy={i?149:151} r="10" fill={paint('shine')}/><circle cx={x} cy={i?149:151} r="3" fill="#e4fff8"/></g>)}
  <g transform="translate(359 159)">
   <circle r="39" fill={paint('shine')}/><circle r="20" stroke={lit} strokeWidth="1.5" fill="#282544"/>
   {connected?<path d="m-8 0 5 5L8-6" fill="none" stroke={lit} strokeLinecap="round" strokeLinejoin="round" strokeWidth="3.6"/>:
    <g fill={lit}>{[-7,0,7].map(x=><circle key={x} cx={x} r="2"/>)}</g>}
  </g>
 </svg>
}
