"""Build locally from the selected disc using the verified toolchain."""
import os,sys,subprocess,hashlib,time,json,shutil,concurrent.futures,threading
from pathlib import Path
root=Path(__file__).resolve().parent
os.chdir(root)
sys.path.insert(0,str(root/'project/tools'))
from disc_image import extract
from patch_native import patch as native
from patch_menu import patch as menus
app=root/'app'
dist=app/'dist'
tools=root/'tools'
gen=root/'project/generated/default'
obj=root/'obj'
flags=json.loads((tools/'config.json').read_text())
def stage(n,text):
 print('@'+str(n)+' '+text,flush=True)
def run(*cmd):
 subprocess.run([str(x) for x in cmd],check=True,creationflags=subprocess.CREATE_NO_WINDOW|subprocess.BELOW_NORMAL_PRIORITY_CLASS)
def build(iso,jobs):
 assert iso.is_file()and iso.suffix.lower()=='.iso'
 os.environ['PATH']=str(dist)+';'+str(Path(os.environ['SystemRoot'])/'System32')
 for k in ('LIB','INCLUDE','LIBPATH','CL','LINK','_CL_','VCToolsInstallDir','VSINSTALLDIR','WindowsSdkDir','CPATH','CPLUS_INCLUDE_PATH','LLVM_PROFILE_FILE','CCC_OVERRIDE_OPTIONS','CLANG_CONFIG_FILE_USER_DIR','CLANG_CONFIG_FILE_SYSTEM_DIR','LLD_REPRODUCE'):os.environ.pop(k,None)
 sys.path.insert(0,str(root))
 from windows_sdk import prepare
 prepare(root)
 stage(13,'Verifying the disc')
 extract(iso,root)
 stage(17,'Preparing the five menu languages')
 menus(Path('dist/assets/resource/flash/flash.rpf'),True)
 shutil.move(root/'dist/assets',dist/'assets')
 stage(21,'Generating code from the disc')
 run(tools/'bin/rexglue.exe','codegen','project/tabletennis_manifest.toml','--ignore-stamp')
 native(gen)
 stage(26,'Preparing the compiler')
 obj.mkdir(exist_ok=True)
 cc=[tools/'bin/clang.exe','--no-default-config',*flags['flags'],'-I',gen]
 for k in flags['includes']:
  d=tools/'include'/k
  if d.is_dir():cc.extend(['-I' if k in ['over','project','src']else '-isystem',d])
 pch=obj/'headers.pch'
 run(*cc,'-x','c++-header',gen/'tabletennis_pch.h','-o',pch)
 files=[gen/'tabletennis_init.cpp',gen/'tabletennis_register.cpp',*sorted(gen.glob('tabletennis_recomp.*.cpp'),key=lambda f:int(f.stem.split('.')[-1]))]
 if len(files)!=89:raise RuntimeError('Unexpected translation output')
 def output(f):return obj/(f.name+'.obj')
 cancel=threading.Event()
 def compilefile(f):
  if cancel.is_set():return
  try:run(*cc,'-include-pch',pch,'-c',f,'-o',output(f))
  except Exception:
   cancel.set();raise
 with concurrent.futures.ThreadPoolExecutor(max_workers=jobs)as ex:
  results=[ex.submit(compilefile,f)for f in files]
  for i,r in enumerate(concurrent.futures.as_completed(results),1):
   r.result()
   if not cancel.is_set():stage(29+int(60*i/len(files)),f'Compiling  {i} / {len(files)}')
 stage(90,'Linking the game')
 hosts=list((tools/'host').glob('*.obj'))
 assert len(hosts)==13
 run(tools/'bin/lld-link.exe','/machine:x64','/subsystem:windows','/manifest:embed','/version:0.0','/out:app/dist/tabletennis.exe','/libpath:tools/lib',*[output(f)for f in files],*hosts,*flags['libs'])
 if (dist/'tabletennis.exe').stat().st_size<25000000:raise RuntimeError('Incomplete game')
 (dist/'settings.ini').write_text('iso_path='+str(iso)+'\nresolution=1080p\nframerate=60\nfullscreen=false\nshow_fps=false\naa=none\npost=fsr\n',encoding='utf-8')
 (dist/'timing.txt').write_text('120 1 0 0\n',encoding='ascii')
 stage(94,'Local build validated')
if __name__=='__main__':build(Path(sys.argv[1]).resolve(strict=True),max(1,min(6,int(sys.argv[2]))))
