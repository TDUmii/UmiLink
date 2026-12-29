import {test} from 'node:test'
import assert from 'node:assert/strict'
import {execFileSync} from 'node:child_process'
import {existsSync,mkdtempSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import path from 'node:path'

test('Android cache and update retention protect active downloads and unrelated files',t=>{
 const temp=mkdtempSync(path.join(tmpdir(),'umi-cache-test-'))
 t.after(()=>rmSync(temp,{recursive:true,force:true}))
 const bin=[process.env.JAVA_HOME,process.platform==='win32'&&'C:\\Program Files\\Java\\jdk-17']
   .filter(Boolean).map(d=>path.join(d,'bin')).find(d=>existsSync(path.join(d,process.platform==='win32'?'javac.exe':'javac')))
 const run=(command,args)=>execFileSync(bin?path.join(bin,command):command,args,{encoding:'utf8',windowsHide:true})
 run('javac',['--release','8','-encoding','UTF-8','-d',temp,'android/src/vn/umi/codexlink/StorageMaintenance.java','tests/StorageMaintenanceTest.java'])
 const result=run('java',['-cp',temp,'vn.umi.codexlink.StorageMaintenanceTest',temp])
 assert.match(result,/Storage checks passed/)
 t.diagnostic(result.trim())
})
