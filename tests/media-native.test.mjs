import {test} from 'node:test'
import assert from 'node:assert/strict'
import {execFileSync} from 'node:child_process'
import {existsSync,mkdtempSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import path from 'node:path'

test('Android metered permissions, strict limits, bounded pulls, cancellation and local seek',t=>{
 const temp=mkdtempSync(path.join(tmpdir(),'umi-media-test-'))
 t.after(()=>rmSync(temp,{recursive:true,force:true}))
 const bin=[process.env.JAVA_HOME,process.platform==='win32'&&'C:\\Program Files\\Java\\jdk-17']
   .filter(Boolean).map(d=>path.join(d,'bin')).find(d=>existsSync(path.join(d,process.platform==='win32'?'javac.exe':'javac')))
 const run=(command,args)=>execFileSync(bin?path.join(bin,command):command,args,{encoding:'utf8',windowsHide:true})
 run('javac',['--release','8','-encoding','UTF-8','-d',temp,'android/src/vn/umi/codexlink/MediaData.java','android/src/vn/umi/codexlink/PcChoice.java','android/src/vn/umi/codexlink/Reconnect.java','android/src/vn/umi/codexlink/MonthlyUsage.java','tests/MonthlyUsageTest.java','tests/MediaDataTest.java'])
 const result=run('java',['-cp',temp,'vn.umi.codexlink.MediaDataTest',temp])
 assert.match(result,/Media checks passed/)
 t.diagnostic(result.trim())
 const monthly=run('java',['-cp',temp,'vn.umi.codexlink.MonthlyUsageTest'])
 assert.match(monthly,/Monthly usage checks passed/)
 t.diagnostic(monthly.trim())
 run('javac',['--release','8','-encoding','UTF-8','-d',temp,'android/src/vn/umi/codexlink/UpdateClock.java','android/src/vn/umi/codexlink/CompletionCursor.java','tests/SignalsTest.java'])
 const signals=run('java',['-cp',temp,'vn.umi.codexlink.SignalsTest'])
 assert.match(signals,/Update timer and completion cursor checks passed/)
 t.diagnostic(signals.trim())
})
