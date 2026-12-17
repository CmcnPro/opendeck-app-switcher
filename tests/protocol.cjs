// Minimal mock Stream Deck host; run with node tests/protocol.cjs on Windows.
const http = require('node:http'), crypto = require('node:crypto'), {spawn, execFileSync} = require('node:child_process'), path = require('node:path');
const storeId = execFileSync('powershell.exe', ['-NoProfile','-Command', "(Get-StartApps | Where-Object { $_.AppID -like '*!*' } | Select-Object -First 1).AppID"], {encoding:'utf8'}).trim();
if (!storeId) throw Error('No packaged Start app found for the icon test');
const server = http.createServer();
const timeout = setTimeout(() => { console.error('Timed out'); process.exit(1); }, 15000);
let child;
function frame(obj) { const data = Buffer.from(JSON.stringify(obj)); if (data.length < 126) return Buffer.concat([Buffer.from([0x81, data.length]), data]); const header=Buffer.alloc(4); header[0]=0x81; header[1]=126; header.writeUInt16BE(data.length,2); return Buffer.concat([header,data]); }
server.on('upgrade', (req, socket) => {
  const accept = crypto.createHash('sha1').update(req.headers['sec-websocket-key']+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64');
  socket.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: '+accept+'\r\n\r\n');
  let buffer = Buffer.alloc(0), step = 0;
  socket.on('data', data => {
    buffer = Buffer.concat([buffer,data]);
    while (buffer.length >= 2) {
      let n = buffer[1]&127, off = 2;
      if (n === 126) { if (buffer.length<4) return; n=buffer.readUInt16BE(2); off=4; }
      if (n === 127) { if (buffer.length<10) return; n=Number(buffer.readBigUInt64BE(2)); off=10; }
      const masked=buffer[1]&128; if (buffer.length < off+(masked?4:0)+n) return;
      let key; if (masked) { key=buffer.subarray(off,off+4); off+=4; }
      let body=Buffer.from(buffer.subarray(off,off+n)); buffer=buffer.subarray(off+n);
      if (masked) for(let i=0;i<body.length;i++) body[i]^=key[i%4];
      const msg=JSON.parse(body.toString());
      if(step===0 && msg.event==='registerPlugin') { step++; socket.write(frame({event:'willAppear',context:'test',payload:{settings:{path:'C:\\Windows\\System32\\notepad.exe'}}})); }
      else if(step===1 && msg.event==='setImage') { if(!msg.payload.image.startsWith('data:image/png;base64,') || Buffer.from(msg.payload.image.split(',')[1],'base64').subarray(0,8).toString('hex') !== '89504e470d0a1a0a') throw Error('invalid icon'); step++; socket.write(frame({event:'didReceiveSettings',context:'test',payload:{settings:{path:'Z:\\does-not-exist.exe'}}})); }
      else if(step===2 && msg.event==='setImage') { if(msg.payload.image!=='') throw Error('missing image must reset'); step++; socket.write(frame({event:'keyUp',context:'test'})); }
      else if(step===3 && msg.event==='showAlert') { step++; socket.write(frame({event:'didReceiveSettings',context:'test',payload:{settings:{appId:storeId}}})); }
      else if(step===4 && msg.event==='setImage') { if(!msg.payload.image.startsWith('data:image/png;base64,')) throw Error('Store icon not found for '+storeId); console.log('PASS: registration, EXE icon, invalid-path alert, packaged app icon: '+storeId); clearTimeout(timeout); socket.destroy(); child.kill(); server.close(); }
    }
  });
});
server.listen(0,'127.0.0.1',() => { child=spawn(path.resolve(__dirname,'../plugin/com.local.appswitcher.sdPlugin/AppSwitcher.exe'),['-port',String(server.address().port),'-pluginUUID','test-plugin','-registerEvent','registerPlugin']); child.on('exit',code=>{ if(code && code!==1) console.error('plugin exited',code); }); });
