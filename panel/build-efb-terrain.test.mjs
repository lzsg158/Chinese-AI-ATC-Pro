import {test} from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import os from "node:os";
import {APP, PACKAGE, APP_PREFIX, renderAppSource, prepareSdkProject,
    verifyCommunityPackage, installCommunityPackage} from "./build-efb-terrain.mjs";

// Synthetic SDK shape, not Microsoft/Asobo source or a game integration test.
const sdkApp = `import { App, AppView, TVNode } from "local-efb-api";
import { FSComponent, VNode } from "@microsoft/msfs-sdk";
export class TemplateApp extends App {}`;
function put(root,relative,text) {
    const p=path.join(root,relative);fs.mkdirSync(path.dirname(p),{recursive:true});fs.writeFileSync(p,text);return p;
}
function temp(t) {
    const root=fs.mkdtempSync(path.join(os.tmpdir(),"atc-efb-test-"));
    t.after(()=>fs.rmSync(root,{recursive:true,force:true}));return root;
}
function sample(root, overrides={}) {
    const sdk=path.join(root,"SDK"), base=path.join(sdk,"Samples/DevmodeProjects/EFB");
    put(base,"PackageSources/efb_api/package.json",'{"name":"efb_api"}');
    put(base,"PackageSources/efb_api/README.md","Do not rename TemplateApp in SDK API");
    put(base,"PackageSources/TemplateApp/package.json",'{"name":"template-app","scripts":{"build":"example"}}');
    put(base,"PackageSources/TemplateApp/src/TemplateApp.tsx",overrides.source??sdkApp);
    put(base,"PackageSources/TemplateApp/src/index.ts",'import { TemplateApp } from "./TemplateApp"; register(TemplateApp);');
    put(base,"PackageSources/TemplateApp/dist/old.js","stale");
    put(base,"PackageSources/TemplateApp/node_modules/fake/index.js","stale");
    put(base,"EFBTemplateAppProject.xml",'<PackageProject><Packages><Package>PackageDefinitions/efb_apps_template.xml</Package></Packages></PackageProject>');
    put(base,"PackageDefinitions/efb_apps_template.xml",overrides.xml??
        '<AssetPackage Version="1.0.0"><ItemSettings><Title>TemplateApp</Title><Creator>SDK</Creator></ItemSettings><AssetGroups><AssetGroup Name="EFB"><Type Version="0">Copy</Type><AssetDir>PackageSources/TemplateApp/dist/</AssetDir><OutputDir>html_ui/efb_ui/efb_apps/TemplateApp/</OutputDir></AssetGroup></AssetGroups></AssetPackage>');
    return {sdk,base};
}
function built(root, extra = []) {
    const pkg=path.join(root,PACKAGE);
    const files=[[APP_PREFIX+APP+".js","const terrain='ChineseAiAtc.Terrain.Request.v1';"],
        [APP_PREFIX+"Assets/ChineseAiAtcTerrain.svg","<svg/>"],...extra];
    for(const [name,text] of files)put(pkg,name,text);
    put(pkg,"manifest.json",JSON.stringify({title:"Chinese AI ATC Terrain",creator:"Chinese AI ATC Pro",package_version:"0.1.0"}));
    put(pkg,"layout.json",JSON.stringify({content:files.map(([name,text])=>({path:name,size:Buffer.byteLength(text)}))}));
    return pkg;
}
test("original app has real lifecycle hooks and imports SDK modules, retaining named/default export",()=>{
    const source=renderAppSource(sdkApp);
    assert.match(source,/from "local-efb-api"/);
    assert.match(source,/from "@microsoft\/msfs-sdk"/);
    assert.match(source,/export class ChineseAiAtcTerrainApp extends App/);
    assert.match(source,/terrain\.activate\(this\)/);
    assert.match(source,/onPause\(\): void/);
    assert.match(source,/terrain\.deactivate\(this\)/);
    assert.match(source,/等待 Host 实际查询/);
    assert.doesNotMatch(source,/@@/);
    assert.match(renderAppSource(sdkApp.replace("export class","export default class")),/export default class ChineseAiAtcTerrainApp/);
    assert.throws(()=>renderAppSource(sdkApp.replace("AppView,","")),/AppView/);
    assert.match(renderAppSource(sdkApp+"\nEFB_API.use(TemplateApp);"),/efbContainer.use\(ChineseAiAtcTerrainApp\)/);
    assert.throws(()=>renderAppSource(sdkApp+"\nEFB_API.use(TemplateApp, options);"),/注册入口不明确/);
});
test("prepare preserves local SDK, isolates identity, replaces app and redirects package Copy group",t=>{
    const root=temp(t), {sdk,base}=sample(root), work=path.join(root,"work");
    const descriptor=prepareSdkProject(sdk,work);
    assert.equal(descriptor.state,"prepared-not-built");
    assert.equal(descriptor.package,PACKAGE);
    assert.equal(fs.readFileSync(path.join(base,"PackageSources/TemplateApp/src/TemplateApp.tsx"),"utf8"),sdkApp);
    assert.equal(fs.readFileSync(path.join(work,"PackageSources/efb_api/README.md"),"utf8"),"Do not rename TemplateApp in SDK API");
    const app=path.join(work,descriptor.appDir);
    assert.match(fs.readFileSync(path.join(app,"src/index.ts"),"utf8"),/register\(ChineseAiAtcTerrainApp\)/);
    assert.ok(fs.existsSync(path.join(app,"src",APP+".tsx")));
    assert.ok(fs.existsSync(path.join(app,"src/efb-terrain-lifecycle.mjs")));
    assert.ok(!fs.existsSync(path.join(app,"dist")));
    assert.ok(!fs.existsSync(path.join(app,"node_modules")));
    const xml=fs.readFileSync(path.join(work,"PackageDefinitions",PACKAGE+".xml"),"utf8");
    assert.match(xml,/Chinese AI ATC Terrain/);
    assert.ok(xml.includes("PackageSources\\ChineseAiAtcTerrainApp\\dist\\"));
    assert.ok(!xml.includes("TemplateApp"));
    assert.throws(()=>prepareSdkProject(sdk,work),/已存在/);
    assert.throws(()=>prepareSdkProject(sdk,path.join(sdk,"work")),/SDK 内部/);
});
test("unsupported SDK sample fails without touching existing files",t=>{
    const root=temp(t), {sdk,base}=sample(root,{source:"export const sample=1;"});
    const work=path.join(root,"work");
    assert.throws(()=>prepareSdkProject(sdk,work),/SDK 导入/);
    assert.ok(!fs.existsSync(work));
    assert.equal(fs.readFileSync(path.join(base,"PackageSources/TemplateApp/src/TemplateApp.tsx"),"utf8"),"export const sample=1;");
});
test("package override and wrong namespace fail before publication of workspace",t=>{
    const root=temp(t), {sdk,base}=sample(root);
    const def=path.join(base,"PackageDefinitions/efb_apps_template.xml");
    const original=fs.readFileSync(def,"utf8");
    fs.writeFileSync(def,original.replace("</AssetPackage>","<GloballyOverridenBaseSimFiles><GloballyOverridenBaseSimFile>abc</GloballyOverridenBaseSimFile></GloballyOverridenBaseSimFiles></AssetPackage>"));
    assert.throws(()=>prepareSdkProject(sdk,path.join(root,"work")),/覆盖/);
    assert.ok(!fs.existsSync(path.join(root,"work")));
    fs.writeFileSync(def,original.replace("html_ui/efb_ui/efb_apps/TemplateApp/","html_ui/efb_ui/efb_apps/StockApp/"));
    assert.throws(()=>prepareSdkProject(sdk,path.join(root,"work")),/独立 EFB Copy 资产组/);
});
test("strict package validation and safe install, never overwrite",t=>{
    const root=temp(t), pkg=built(root);
    assert.equal(verifyCommunityPackage(pkg).state,"verified-files-not-simulator-tested");
    const community=path.join(root,"Community");fs.mkdirSync(community);
    const installed=installCommunityPackage(pkg,community);
    assert.equal(installed.destination,path.join(community,PACKAGE));
    assert.equal(verifyCommunityPackage(installed.destination).files,2);
    assert.throws(()=>installCommunityPackage(pkg,community),/不覆盖/);
    const other=path.join(root,"Official");fs.mkdirSync(other);
    assert.throws(()=>installCommunityPackage(pkg,other),/Community/);
});
test("layout tampering, missing protocol, and unrelated game files are rejected",t=>{
    const root=temp(t),pkg=built(root);
    const js=path.join(pkg,APP_PREFIX,APP+".js");
    fs.appendFileSync(js,"x");
    assert.throws(()=>verifyCommunityPackage(pkg),/layout 文件不匹配/);
    fs.rmSync(pkg,{recursive:true});built(root,[["html_ui/efb_ui/efb_apps/Stock/Stock.js","x"]]);
    assert.throws(()=>verifyCommunityPackage(pkg),/非独立 EFB/);
    fs.rmSync(pkg,{recursive:true});built(root);
    const layout=JSON.parse(fs.readFileSync(path.join(pkg,"layout.json"),"utf8"));
    layout.content.push({...layout.content[0]});
    fs.writeFileSync(path.join(pkg,"layout.json"),JSON.stringify(layout));
    assert.throws(()=>verifyCommunityPackage(pkg),/layout 文件不匹配/);
    fs.rmSync(pkg,{recursive:true});built(root);
    const invalid="not a terrain protocol";
    fs.writeFileSync(js,invalid);
    layout.content=layout.content.slice(0,2);layout.content[0].size=Buffer.byteLength(invalid);
    fs.writeFileSync(path.join(pkg,"layout.json"),JSON.stringify(layout));
    assert.throws(()=>verifyCommunityPackage(pkg),/未包含地形查询协议/);
});

test("SDK variant: named package, inline Container use, ContentInfo, shipped efb_api dist and lower-case package layout",t=>{
    const root=temp(t), {sdk,base}=sample(root);
    const def=path.join(base,"PackageDefinitions/efb_apps_template.xml");
    const xml=fs.readFileSync(def,"utf8").replace("<AssetGroups>",
        '<AssetGroups><AssetGroup Name="ContentInfo"><Type>ContentInfo</Type><AssetDir>PackageSources/ContentInfo/</AssetDir><OutputDir>ContentInfo/</OutputDir></AssetGroup>')
        .replace("<OutputDir>html_ui/","<OutputDir>./html_ui/");
    fs.unlinkSync(def);put(base,"PackageDefinitions/mycompany-efb-templateapp.xml",xml);
    put(base,"EFBTemplateAppProject.xml",'<PackageProject><Packages><Package>PackageDefinitions/mycompany-efb-templateapp.xml</Package></Packages></PackageProject>');
    const app=path.join(base,"PackageSources/TemplateApp");
    fs.unlinkSync(path.join(app,"src/index.ts"));
    put(app,"src/TemplateApp.tsx",sdkApp.replace("export class","class")+"\nwindow.EFB_API.use(TemplateApp);");
    put(base,"PackageSources/efb_api/dist/runtime.js","sdk runtime");
    put(app,"src/Components/SamplePage.tsx","demo");
    const work=path.join(root,"work"), d=prepareSdkProject(sdk,work);
    assert.match(fs.readFileSync(path.join(work,d.appDir,"src",APP+".tsx"),"utf8"),/efbContainer.use\(ChineseAiAtcTerrainApp\)/);
    assert.ok(fs.existsSync(path.join(work,"PackageSources/efb_api/dist/runtime.js")));
    assert.ok(!fs.existsSync(path.join(work,d.appDir,"src/Components")));
    assert.doesNotMatch(fs.readFileSync(path.join(work,"PackageDefinitions",PACKAGE+".xml"),"utf8"),/ContentInfo/);
    const pkg=built(root);
    const layout=JSON.parse(fs.readFileSync(path.join(pkg,"layout.json"),"utf8"));
    for(const item of layout.content)item.path=item.path.toLowerCase();
    fs.writeFileSync(path.join(pkg,"layout.json"),JSON.stringify(layout));
    assert.equal(verifyCommunityPackage(pkg).files,2);
});
