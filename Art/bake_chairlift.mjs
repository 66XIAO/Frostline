// Run via bake_chairlift.py. Execute the packaged viewer's scene assembly without WebGL.
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
const [viewer, target] = process.argv.slice(2);
const moduleAt = name => import(pathToFileURL(path.join(viewer, name)));
const T = await moduleAt('vendor/three/three.module.js');
const {GLTFLoader} = await moduleAt('vendor/three/addons/loaders/GLTFLoader.js');
const lift = await moduleAt('liftline.js'), resort = await moduleAt('resort.js');
const trees = await moduleAt('trees.js'), terrain = await moduleAt('terrain.js');
globalThis.self = globalThis;
globalThis.createImageBitmap = async () => ({width: 1, height: 1, close(){}});
globalThis.ProgressEvent ??= class {constructor(type, data){Object.assign(this, data)}};
const palette = fs.readFileSync(path.join(viewer, 'palette.rgb'));
const loader = new GLTFLoader();
async function models(names, folder, prefix='') {
    const entries = await Promise.all(names.map(async name => {
        const bytes = fs.readFileSync(path.join(viewer, '../glb', folder, prefix+name+'.glb'));
        const gltf = await loader.parseAsync(bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset+bytes.byteLength), '');
        return [name, gltf];
    }));
    return Object.fromEntries(entries);
}
const scene = new T.Scene(), kit = await models([...lift.MODELS,...resort.RESORT], '');
const props = await models(resort.PROPS, 'props'), treeKit = await models(trees.TREES,'trees','Tree_');
const source = fs.readFileSync(path.join(viewer,'viewer.js'),'utf8');
const build = source.slice(source.indexOf('function buildMountain()'),source.indexOf('function setForest('));
let snow;
const args = {...lift, ...resort, ...terrain, kit, props, scene, state:{carrier:'Chair_Quad',forest:'Mixed'},
    snowMesh:(ground,options)=>(snow=terrain.snowMesh(ground,options)),
    makeForest:spots=>scene.add(trees.forest(treeKit,trees.FORESTS.Mixed,spots)), setStatus:()=>{},
    CARRIER_LABELS:{Chair_Quad:'Quad'}};
const anchors = source.match(/const BASE = [^\n]+/)[0]+'\n'+source.match(/const SUMMIT = [^\n]+/)[0];
new Function(...Object.keys(args), anchors+'\nlet line,spots;function setForest(){makeForest(spots)}\n'+build+'\nbuildMountain()')(...Object.values(args));
scene.updateMatrixWorld(true);
scene.remove(snow);

const groundY = (x,z) => {
    const field=snow.geometry.attributes.position, step=5, cols=177;
    const gx=(x+420)/step, gz=(z+980)/step, i=Math.floor(gx), j=Math.floor(gz);
    const a=j*cols+i, u=gx-i, v=gz-j, y=k=>field.getY(k);
    return u+v<=1 ? y(a)+u*(y(a+1)-y(a))+v*(y(a+cols)-y(a))
        : y(a+cols+1)+(1-u)*(y(a+cols)-y(a+cols+1))+(1-v)*(y(a+1)-y(a+cols+1));
};
// Author sparse, readable obstacles in the groomed corridor. The route passes the
// genuine base lodge and parked snowcat before entering the next stretch of mountain.
const routeProps=[];
for(const [name,x,z,scale,yaw] of [
    ['Rock_Boulder',95,-536,1.2,.3], ['Log_Fallen',81,-369,1.2,1.2],
    ['Rock_Boulder',79,-209,1.55,-.6], ['Log_Fallen',57,-49,1.35,1.4],
    ['Lodge_Summit',58,105,.67,.8], ['Lodge_Summit',31,202,.65,-.7],
    ['Rock_Boulder',41,267,1.35,.8],
]){
    const object=(props[name]??kit[name]).scene.clone(true);
    object.position.set(x,groundY(x,z)-.12,z);
    object.rotation.y=yaw;object.scale.setScalar(scale);
    scene.add(object);routeProps.push(object);
}
scene.updateMatrixWorld(true);

// z=0 in Unity is 50 m below the summit. Retain the original mountain grid and triangle split.
const buffers=[];
const putInt = n => {const b=Buffer.alloc(4);b.writeInt32LE(n);buffers.push(b);};
const floats = array => buffers.push(Buffer.from(Float32Array.from(array).buffer));
const pos = snow.geometry.attributes.position, shade = snow.geometry.attributes.color;
putInt(0x31524d43); putInt(177); putInt(273);
floats(Array.from({length:pos.count},(_,i)=>pos.getY(i)));
buffers.push(Buffer.from(Array.from({length:pos.count},(_,i)=>Math.round(shade.getX(i)*255))));
const library=[], instances=[];
const geometries=new Map(), matrix=new T.Matrix4();
scene.traverseVisible(mesh=>{
    if(!mesh.isMesh)return;
    const geo=mesh.geometry, mat=mesh.material, key=geo.uuid+mat.uuid;
    let id=geometries.get(key);
    if(id===undefined){id=library.length;geometries.set(key,id);library.push([geo,mat]);}
    for(let i=0;i<(mesh.isInstancedMesh?mesh.count:1);i++){
        if(mesh.isInstancedMesh){mesh.getMatrixAt(i,matrix);matrix.premultiply(mesh.matrixWorld);}
        else matrix.copy(mesh.matrixWorld);
        const e=matrix.elements, x=e[12], z=e[14];
        // Groom a 25 m wide run beside the lift. Only scattered vegetation/rocks are cleared.
        const local=z+670, village=Math.max(0,1-Math.abs(local-813)/104);
        const trail=55+(140-z)*46/860-12*village*village*(3-2*village);
        if((mesh.parent?.name==='Forest'||mesh.parent?.name==='Rocks and timber') &&
           Math.abs(x-trail)<17)continue;
        instances.push([id,e.slice()]);
    }
});
putInt(library.length);
for(const [geo,mat] of library){
    const p=geo.attributes.position,n=geo.attributes.normal,c=geo.attributes.color,uv=geo.attributes.uv;
    const idx=geo.index?Array.from(geo.index.array):Array.from({length:p.count},(_,i)=>i);
    putInt(p.count);putInt(idx.length);
    const vert=Buffer.alloc(p.count*28);
    for(let i=0;i<p.count;i++){
        const offset=i*28;
        [p.getX(i),p.getY(i),p.getZ(i),n?.getX(i)??0,n?.getY(i)??1,n?.getZ(i)??0].forEach((a,k)=>vert.writeFloatLE(a,offset+k*4));
        const col=mat.color?.clone()??new T.Color(1,1,1);
        if(c){col.multiply(new T.Color(c.getX(i),c.getY(i),c.getZ(i)));}
        col.convertLinearToSRGB();
        if(mat.map && uv){
            const w=palette.readInt32LE(0), h=palette.readInt32LE(4);
            const px=Math.min(w-1,Math.max(0,Math.floor(uv.getX(i)*w)));
            const py=Math.min(h-1,Math.max(0,Math.floor(uv.getY(i)*h)));
            const j=8+3*(py*w+px);
            col.r*=palette[j]/255;col.g*=palette[j+1]/255;col.b*=palette[j+2]/255;
        }
        [col.r,col.g,col.b,1].forEach((v,k)=>vert[offset+24+k]=Math.min(255,Math.max(0,Math.round(v*255))));
    }
    buffers.push(vert);
    for(let i=0;i<idx.length;i+=3)[idx[i+1],idx[i+2]]=[idx[i+2],idx[i+1]];
    buffers.push(Buffer.from(Uint32Array.from(idx).buffer));
}
putInt(instances.length);
for(const [id,m] of instances){putInt(id);floats(m);}
// Collider geometry is stored in model-local axes, including the actual placement
// and yaw of the two imported valley landmarks. Exterior roof trim may overhang.
const solids=[...scene.getObjectByName('Resort').children.slice(0,2),...routeProps];
putInt(solids.length);
for(const obj of solids){
    const local=new T.Box3(), inv=new T.Matrix4().copy(obj.matrixWorld).invert();
    obj.traverse(mesh=>{
        if(!mesh.isMesh)return;
        mesh.geometry.computeBoundingBox();
        const relative=new T.Matrix4().multiplyMatrices(inv,mesh.matrixWorld);
        local.union(mesh.geometry.boundingBox.clone().applyMatrix4(relative));
    });
    const center=local.getCenter(new T.Vector3()).applyMatrix4(obj.matrixWorld);
    const size=local.getSize(new T.Vector3()).multiply(obj.scale);
    floats([...center.toArray(),...size.toArray(),obj.rotation.y,obj.position.x,obj.position.z]);
}
const result=Buffer.concat(buffers);
fs.writeFileSync(target,result);
console.log(library.length+' meshes; '+instances.length+' placements; '+pos.count+' height samples; '+result.length+' bytes');

