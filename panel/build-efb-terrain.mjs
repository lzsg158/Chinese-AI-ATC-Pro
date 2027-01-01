// SPDX-License-Identifier: AGPL-3.0-or-later
// Build a separate app from the official, locally installed MSFS 2024 SDK
// sample. This tool never modifies the SDK, aircraft, stock EFB or existing packages.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";

export const APP = "ChineseAiAtcTerrainApp";
export const PACKAGE = "chinese-ai-atc-terrain-efb";
export const APP_PREFIX = "html_ui/efb_ui/efb_apps/" + APP + "/";
const HOME = path.dirname(fileURLToPath(import.meta.url));
const OMIT = new Set(["node_modules", "dist", "packages", "packagesmetadata", "_packageint", "tempbuild", ".git", ".vs", "obj", "bin"]);
const TEXT_FILE = /\.(tsx?|[cm]?js|json|xml|s?css|html|md|txt|code-workspace|yaml|yml)$/i;
const MODULE_FILES = ["coherent-terrain-profile-adapter.mjs", "efb-terrain-lifecycle.mjs", "efb-terrain-lifecycle.d.mts"];
const exists = p => fs.existsSync(p);
const fail = message => { throw new Error(message); };
const read = p => fs.readFileSync(p, "utf8").replace(/^\uFEFF/, "");
const write = (p, value) => fs.writeFileSync(p, value, "utf8");
const rel = (base, value) => path.relative(base, value).replaceAll("\\", "/");
const inside = (base, value) => {
    const relative = path.relative(base, value);
    return relative === "" || (!relative.startsWith(".." + path.sep) && relative !== ".." && !path.isAbsolute(relative));
};
function newName(value) {
    return value.replaceAll("EFBTemplateAppProject", "ChineseAiAtcTerrainProject")
        .replaceAll("efb_apps_template", PACKAGE)
        .replaceAll("mycompany-efb-templateapp", PACKAGE)
        .replaceAll("TemplateApp", APP)
        .replaceAll("templateapp", APP.toLowerCase())
        .replaceAll("template-app", "chinese-ai-atc-terrain-app")
        .replaceAll("template_app", "chinese_ai_atc_terrain_app");
}
function listFiles(root, skip = false) {
    const files = [];
    function visit(dir) {
        for (const entry of fs.readdirSync(dir, {withFileTypes:true})) {
            const p = path.join(dir, entry.name);
            const api = rel(root,p).split("/").includes("efb_api");
            // The SDK EFB API may ship its own dist/bin; retain it unchanged.
            if (skip && (api ? ["node_modules",".git"].includes(entry.name.toLowerCase())
                : OMIT.has(entry.name.toLowerCase()))) continue;
            if (entry.isSymbolicLink()) fail("不允许符号链接：" + p);
            if (entry.isDirectory()) visit(p);
            else if (entry.isFile()) files.push(p);
            else fail("不支持的文件类型：" + p);
        }
    }
    visit(root);
    return files;
}
function cloneSample(source, destination) {
    for (const file of listFiles(source, true)) {
        const relative = rel(source, file);
        // SDK API is a sibling dependency, copied byte-for-byte and never rewritten.
        const apiFile = relative.split("/").includes("efb_api");
        const target = path.join(destination, apiFile ? relative : newName(relative));
        if (exists(target)) fail("重名文件：" + target);
        fs.mkdirSync(path.dirname(target), {recursive:true});
        const text = TEXT_FILE.test(file) || path.basename(file).startsWith(".env");
        if (!apiFile && text) write(target, newName(read(file)));
        else fs.copyFileSync(file, target, fs.constants.COPYFILE_EXCL);
    }
}
function moduleFor(source, symbol) {
    const modules = [];
    for (const match of source.matchAll(/\bimport\s*\{([^}]+)\}\s*from\s*["']([^"'\r\n]+)["']/g)) {
        if (match[1].split(",").some(part => part.trim() === symbol))
            modules.push(match[2]);
    }
    if (modules.length !== 1) fail("不能唯一识别 SDK 导入：" + symbol);
    return modules[0];
}

export function renderAppSource(sdkSource, appTemplate = read(path.join(HOME, "efb-terrain-app.tsx.in"))) {
    const efb = moduleFor(sdkSource, "App");
    if (moduleFor(sdkSource, "AppView") !== efb) fail("不兼容的 EFB App/AppView 导入");
    const avionics = moduleFor(sdkSource, "FSComponent");
    // SDK variants may register inline (the main TSX is the esbuild entry)
    // or export the class to a separate entrypoint. Accept exactly one simple
    // documented Container.use(AppClass) call; never invent registration.
    const classes = [...sdkSource.matchAll(/(?:\b(export)(?:\s+(default))?\s+)?\bclass\s+TemplateApp\s+extends\s+App\b/g)];
    if (classes.length !== 1) fail("SDK 模板未暴露唯一 TemplateApp 类");
    const inline = [...sdkSource.matchAll(/\bEFB_API\s*\.\s*use\s*\(\s*(?:new\s+)?TemplateApp(?:\s*\(\s*\))?\s*\)/g)];
    const anyInline = [...sdkSource.matchAll(/\bEFB_API\s*\.\s*use\s*\(/g)];
    if (inline.length !== anyInline.length || inline.length > 1)
        fail("SDK 模板注册入口不明确");
    if (!inline.length && !classes[0][1]) fail("SDK 模板未导出应用或注册入口");
    const exportPrefix = classes[0][1] ? (classes[0][2] ? "export default " : "export ") : "";
    const registration = inline.length
        ? '\nimport type { Container } from ' + JSON.stringify(efb)
            + ';\nconst efbContainer = (window as unknown as { EFB_API: Container }).EFB_API;\nefbContainer.use(ChineseAiAtcTerrainApp);\n'
        : "";
    return appTemplate.replace("@@EFB_MODULE@@", JSON.stringify(efb))
        .replace("@@AVIONICS_MODULE@@", JSON.stringify(avionics))
        .replace("@@EFB_TYPES_MODULE@@", JSON.stringify(efb))
        .replace("@@AVIONICS_TYPES_MODULE@@", JSON.stringify(avionics))
        .replace("@@APP_EXPORT@@", exportPrefix) + registration;
}

function only(items, detail) {
    if (items.length !== 1) fail(detail + "（发现 " + items.length + " 项）");
    return items[0];
}
function xmlTag(text, tag) {
    const matches = [...text.matchAll(new RegExp("<" + tag + ">([^<>]*)</" + tag + ">", "gi"))];
    return only(matches, "模板 XML 无唯一 " + tag)[1].trim();
}
function safeRelative(base, value) {
    const normalized = value.replaceAll("\\", "/");
    if (path.isAbsolute(normalized) || /^[A-Za-z]:/.test(normalized)) fail("不允许绝对路径：" + value);
    return path.resolve(base, normalized);
}

// The package XML is the SDK sample's own project metadata, not an invented
// project format. Check its single Copy group and redirect only its source.
function configurePackage(workspace, project, appDir) {
    const raw = read(project);
    if (!/<PackageProject\b/.test(raw) || /<!DOCTYPE|<!ENTITY/i.test(raw)) fail("不支持的 SDK 工程 XML");
    const relative = xmlTag(raw, "Package");
    const definition = safeRelative(path.dirname(project), relative);
    if (!inside(workspace, definition) || path.basename(definition) !== PACKAGE + ".xml" || !exists(definition))
        fail("SDK 工程未指向独立地形包定义");
    let xml = read(definition);
    if (!/<AssetPackage\b/.test(xml) || /<!DOCTYPE|<!ENTITY|<GloballyOverridenBaseSimFile>/i.test(xml))
        fail("不允许基础游戏文件覆盖或不兼容包定义");
    const groups = [...xml.matchAll(/<AssetGroup\b[^>]*>[\s\S]*?<\/AssetGroup>/gi)].map(x=>x[0]);
    const normalizeDir = value => value.replaceAll("\\", "/").replace(/^(?:\.\/)+/, "").replace(/\/+$/, "") + "/";
    const group = only(groups.filter(g =>
        /<Type(?:\s[^>]*)?>\s*Copy\s*<\/Type>/i.test(g)
        && normalizeDir(xmlTag(g,"OutputDir")).toLowerCase() === APP_PREFIX.toLowerCase()),
        "SDK 模板没有唯一独立 EFB Copy 资产组");
    // Some released SDK versions include an optional ContentInfo thumbnail.
    // Remove only that sample metadata from the disposable copy, not other groups.
    for (const other of groups.filter(g=>g!==group)) {
        if (!/<AssetGroup\b[^>]*Name="ContentInfo"[^>]*>/i.test(other)
            && !/<Type(?:\s[^>]*)?>\s*ContentInfo\s*<\/Type>/i.test(other))
            fail("SDK 模板包含额外非 ContentInfo 资产组");
        xml=xml.replace(other,"");
    }
    const originalAssetDir = xmlTag(group, "AssetDir");
    if (!inside(workspace, safeRelative(path.dirname(project), originalAssetDir)))
        fail("SDK 模板资产源超出工作目录");
    const asset = rel(path.dirname(project), path.join(appDir, "dist")).replaceAll("/", "\\") + "\\";
    xml = xml.replace(group, group.replace(/<AssetDir>[^<>]+<\/AssetDir>/i, "<AssetDir>" + asset + "</AssetDir>")
        .replace(/<OutputDir>[^<>]+<\/OutputDir>/i,"<OutputDir>" + APP_PREFIX.replaceAll("/","\\") + "</OutputDir>"));
    // Set our own title and creator, preserving SDK-generated XML structure.
    xmlTag(xml, "Title"); xmlTag(xml, "Creator");
    xml = xml.replace(/<Title>[^<>]*<\/Title>/i, "<Title>Chinese AI ATC Terrain</Title>")
        .replace(/<Creator>[^<>]*<\/Creator>/i, "<Creator>Chinese AI ATC Pro</Creator>")
        .replace(/<AssetPackage\b([^>]*?)Version="[^"]+"/i, '<AssetPackage$1Version="0.1.0"');
    write(definition, xml);
    return definition;
}

export function prepareSdkProject(sdkRoot, workspace) {
    sdkRoot = fs.realpathSync(sdkRoot);
    workspace = path.resolve(workspace);
    if (exists(workspace)) fail("工作目录已存在，请使用新目录：" + workspace);
    if (inside(sdkRoot, workspace)) fail("工作目录不能位于 SDK 内部");
    const source = path.join(sdkRoot, "Samples", "DevmodeProjects", "EFB");
    const template = path.join(source, "PackageSources", "TemplateApp");
    const api = path.join(source, "PackageSources", "efb_api");
    const entry = path.join(template, "src", "TemplateApp.tsx");
    if (![entry, path.join(template,"package.json"), path.join(api,"package.json")].every(exists))
        fail("未找到 MSFS 2024 SDK 官方 EFB 样板（PackageSources/TemplateApp 与 efb_api）");
    const projects = listFiles(source, true).filter(p => path.basename(p) === "EFBTemplateAppProject.xml");
    const originalProject = only(projects, "未找到唯一官方 EFBTemplateAppProject.xml");
    const content = renderAppSource(read(entry));
    // The separate SDK entrypoint must register/import the application class.
    // Do not accept a template where replacing the source would remove its entry.
    const sourceFiles = listFiles(path.join(template,"src"), true).filter(p => p !== entry && /\.[cm]?tsx?$|\.[cm]?js$/i.test(p));
    if (!content.includes("efbContainer.use(ChineseAiAtcTerrainApp)")
        && !sourceFiles.some(p => /\bTemplateApp\b/.test(read(p))))
        fail("未找到独立 SDK 应用入口，需核对 SDK 模板版本");
    const parent = path.dirname(workspace);
    let ancestor = parent;
    while (!exists(ancestor)) ancestor = path.dirname(ancestor);
    if (inside(sdkRoot,fs.realpathSync(ancestor))) fail("工作目录实际位于 SDK 内部");
    fs.mkdirSync(parent, {recursive:true});
    const realParent = fs.realpathSync(parent);
    if (inside(sdkRoot, realParent)) fail("工作目录实际位于 SDK 内部");
    const stage = fs.mkdtempSync(path.join(realParent,".atc-efb-prepare-"));
    try {
        cloneSample(source, stage);
        const appDir = path.join(stage, "PackageSources", APP);
        const main = path.join(appDir, "src", APP + ".tsx");
        write(main, content);
        // These are optional demo components/styles in the SDK's disposable
        // application copy. The independent app has no dependency on them.
        const demoComponents = path.join(appDir,"src","Components");
        if (exists(demoComponents)) fs.rmSync(demoComponents,{recursive:true,force:true});
        const stylesheet=path.join(appDir,"src", APP + ".scss");
        if (exists(stylesheet)) write(stylesheet,"/* Independent terrain app uses scoped inline styles. */\n");
        for (const filename of MODULE_FILES)
            fs.copyFileSync(path.join(HOME,filename), path.join(appDir,"src",filename), fs.constants.COPYFILE_EXCL);
        const project = path.join(stage, newName(rel(source, originalProject)));
        configurePackage(stage, project, appDir);
        const descriptor = {schema:1, app:APP, package:PACKAGE, sdkRoot,
            project:rel(stage,project), appDir:rel(stage,appDir), apiDir:"PackageSources/efb_api",
            state:"prepared-not-built"};
        write(path.join(stage,"atc-efb-project.json"), JSON.stringify(descriptor,null,2));
        if (exists(workspace)) fail("工作目录已出现，不覆盖");
        fs.renameSync(stage, workspace);
        return descriptor;
    } finally {
        if (exists(stage)) fs.rmSync(stage,{recursive:true,force:true});
    }
}

function command(exe, args, cwd, env = process.env) {
    const result = spawnSync(exe,args,{cwd,env,stdio:"inherit",windowsHide:true,timeout:20*60*1000});
    if (result.error || result.status !== 0) fail("构建命令失败：" + exe + " " + args.join(" "));
}
function npm(args, cwd, env = process.env) {
    // Commands and arguments are fixed, user paths are passed solely as cwd.
    if (process.platform === "win32")
        command(process.env.ComSpec || "cmd.exe",["/d","/c","npm " + args.join(" ")],cwd,env);
    else command("npm",args,cwd,env);
}

export function verifyCommunityPackage(root) {
    root = fs.realpathSync(root);
    if (path.basename(root) !== PACKAGE) fail("包目录名称不正确");
    const manifest = JSON.parse(read(path.join(root,"manifest.json")));
    if (manifest.title !== "Chinese AI ATC Terrain" || manifest.creator !== "Chinese AI ATC Pro"
        || manifest.globally_overriden_base_sim_files?.length) fail("包身份或覆盖声明不合法");
    const layout = JSON.parse(read(path.join(root,"layout.json")));
    if (!Array.isArray(layout.content) || !layout.content.length) fail("包 layout 为空");
    const files = new Map();
    for (const file of listFiles(root)) {
        const actual = rel(root,file);
        const key = actual.toLowerCase();
        if (key === "manifest.json" || key === "layout.json") continue;
        // No aircraft, base instruments, terrain or other app namespaces.
        if (!key.startsWith(APP_PREFIX.toLowerCase()) && !key.startsWith(("ContentInfo/" + PACKAGE + "/").toLowerCase()))
            fail("包包含非独立 EFB 文件：" + actual);
        if (files.has(key)) fail("包文件大小写重名：" + actual);
        files.set(key,{size:fs.statSync(file).size,file});
    }
    const seen = new Set();
    for (const item of layout.content) {
        const key = typeof item.path === "string" ? item.path.toLowerCase() : null;
        if (!key || seen.has(key) || !files.has(key)
            || !Number.isSafeInteger(item.size) || files.get(key).size !== item.size)
            fail("layout 文件不匹配：" + item.path);
        seen.add(key);
    }
    const entry=files.get((APP_PREFIX + APP + ".js").toLowerCase());
    if (seen.size !== files.size || !entry
        || !files.has((APP_PREFIX + "Assets/ChineseAiAtcTerrain.svg").toLowerCase())) fail("缺失应用入口、图标或未列入 layout 的文件");
    if (!read(entry.file).includes("ChineseAiAtc.Terrain.Request.v1"))
        fail("应用入口未包含地形查询协议");
    return {package:PACKAGE, files:files.size, state:"verified-files-not-simulator-tested"};
}

function destinationFor(community) {
    community = fs.realpathSync(community);
    if (!fs.statSync(community).isDirectory() || !/^Community(?:2024)?$/i.test(path.basename(community)))
        fail("请选择现有 MSFS 2024 Community 或 Community2024 目录");
    const destination = path.join(community,PACKAGE);
    if (exists(destination)) fail("同名包已存在，不覆盖：" + destination);
    return destination;
}

export function installCommunityPackage(packageRoot, community) {
    verifyCommunityPackage(packageRoot);
    const destination = destinationFor(community);
    fs.mkdirSync(destination);
    try {
        for (const file of listFiles(packageRoot)) {
            const target = path.join(destination,rel(packageRoot,file));
            fs.mkdirSync(path.dirname(target),{recursive:true});
            fs.copyFileSync(file,target,fs.constants.COPYFILE_EXCL);
            const digest = p => createHash("sha256").update(fs.readFileSync(p)).digest("hex");
            if (digest(file) !== digest(target)) fail("复制文件校验失败：" + target);
        }
        return {...verifyCommunityPackage(destination),destination};
    } catch (error) {
        // Only this invocation's newly created package may be removed.
        fs.rmSync(destination,{recursive:true,force:true});
        throw error;
    }
}

function build(sdkRoot, workspace, steam) {
    workspace = path.resolve(workspace);
    const packager = path.join(fs.realpathSync(sdkRoot),"Tools","bin","fspackagetool.exe");
    if (process.platform !== "win32" || !exists(packager)) fail("需要 Windows 与 MSFS 2024 SDK fspackagetool.exe");
    const d = prepareSdkProject(sdkRoot,workspace);
    const appDir = path.join(workspace,d.appDir), apiDir = path.join(workspace,d.apiDir);
    npm(["install","--no-audit","--no-fund"],apiDir);
    npm(["install","--no-audit","--no-fund"],appDir);
    // Use type checking and the official sample's build command. Do not ship
    // source maps containing local SDK source or deliberately bypass checks.
    fs.appendFileSync(path.join(appDir,".env"),"\nTYPECHECKING=true\nSOURCE_MAPS=false\n");
    npm(["run","build"],appDir,{...process.env,TYPECHECKING:"true",SOURCE_MAPS:"false"});
    const dist = path.join(appDir,"dist");
    if (!exists(path.join(dist,APP+".js"))) fail("SDK 构建未生成独立应用 JS");
    for (const file of listFiles(dist)) {
        if (/\.map$/i.test(file)) fail("SDK 构建包含源映射；请关闭 source maps");
    }
    fs.mkdirSync(path.join(dist,"Assets"),{recursive:true});
    fs.copyFileSync(path.join(HOME,"ChineseAiAtcTerrain.svg"),path.join(dist,"Assets","ChineseAiAtcTerrain.svg"),fs.constants.COPYFILE_EXCL);
    command(packager,[path.join(workspace,d.project),"-outputdir",workspace,"-tempdir",workspace,"-nopause",...(steam?["-forcesteam"]:[])],workspace);
    const packageRoot = path.join(workspace,"Packages",PACKAGE);
    return {...verifyCommunityPackage(packageRoot),packageRoot};
}

function main(args) {
    if (args[0] === "prepare" && args.length === 3) return prepareSdkProject(args[1],args[2]);
    if (args[0] === "build" && (args.length === 3 || (args.length === 4 && args[3] === "--steam")))
        return build(args[1],args[2],args[3] === "--steam");
    if (args[0] === "build-install" && (args.length === 4 || (args.length === 5 && args[4] === "--steam"))) {
        // Validate the target before starting a potentially long SDK build.
        destinationFor(args[3]);
        const built = build(args[1],args[2],args[4] === "--steam");
        return installCommunityPackage(built.packageRoot,args[3]);
    }
    if (args[0] === "verify" && args.length === 2) return verifyCommunityPackage(args[1]);
    if (args[0] === "install" && args.length === 3) return installCommunityPackage(args[1],args[2]);
    fail("用法: node build-efb-terrain.mjs prepare|build <SDK目录> <新工作目录> [--steam]\n"
        + "或 build-install <SDK目录> <新工作目录> <Community目录> [--steam]\n"
        + "或 verify <生成包目录> / install <生成包目录> <Community目录>");
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    try { console.log(JSON.stringify(main(process.argv.slice(2)),null,2)); }
    catch (error) { console.error(error.message); process.exitCode = 1; }
}
