// Road geometry for the routes (out and back loops). Routes already in the file are kept; delete one there to fetch it again.
import fs from 'fs';
const R={
"SM City Lipa → Sabang / Big Ben":[[13.9546,121.1634],[13.9518,121.1620],[13.9482,121.1605],[13.9518,121.1620]],
"Lipa Public Market → DLSL Marawoy":[[13.9412,121.1632],[13.9495,121.1634],[13.9546,121.1635],[13.9579,121.1636],[13.9495,121.1634]],
"SM City Lipa → Robinsons Lipa":[[13.9542,121.1630],[13.9502,121.1582],[13.9468,121.1542],[13.9435,121.1503],[13.9480,121.1558]],
"Lipa Public Market → Tambo Exit":[[13.9416,121.1626],[13.9430,121.1550],[13.9442,121.1480],[13.9458,121.1400],[13.9472,121.1325],[13.9442,121.1480]],
"SM Lipa → STAR Tollway Express":[[13.9550,121.1638],[13.9505,121.1485],[13.9472,121.1325],[13.9505,121.1485]],
// the middle points keep it on the Lipa - Ibaan Provincial Road instead of the tollway
"Redemptorist Lipa → Ibaan Public Market":[[13.93905,121.1588],[13.904204,121.146261],[13.8250705,121.1358291],[13.904204,121.146261]]};
const out=fs.existsSync(process.argv[2])?JSON.parse(fs.readFileSync(process.argv[2],'utf8')):{};
for(const [n,w] of Object.entries(R)){if(out[n])continue;const l=[...w,w[0]];
 const r=await fetch('https://router.project-osrm.org/route/v1/driving/'+l.map(p=>p[1]+','+p[0]).join(';')+'?overview=full&geometries=geojson',{signal:AbortSignal.timeout(20000)});
 const j=await r.json();const rt=j.routes?.[0];
 console.log(n,r.status,rt?.geometry.coordinates.length,'km',(rt?.distance/1000).toFixed(2),'min',(rt?.duration/60).toFixed(1),'snapDist',j.waypoints?.map(x=>Math.round(x.distance)).join(','));
 out[n]=rt.geometry.coordinates.map(c=>[+c[1].toFixed(6),+c[0].toFixed(6)]);}
fs.writeFileSync(process.argv[2],JSON.stringify(out));
