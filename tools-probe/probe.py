import json,re,sys,os,collections
P=[("Windows",r"^microsoft$",r"^windows (server|1[01])"),("M365 Apps",r"^microsoft$",r"365 apps"),("Office LTSC",r"^microsoft$",r"office (ltsc|20)"),("Teams",r"^microsoft$",r"teams"),("Edge",r"^microsoft$",r"edge"),("FSLogix",r"^microsoft$",r"fslogix"),(".NET",r"^microsoft$",r"^\.net"),
("Citrix VDA/CVAD",r"citrix|cloud software",r"virtual (delivery|apps)|vda|cvad"),("Citrix Workspace",r"citrix|cloud software",r"workspace"),("Chrome",r"^google$",r"^chrome$"),("Firefox",r"^mozilla$",r"firefox"),("Acrobat",r"^adobe$",r"acrobat|reader"),
("7-Zip",r"7-?zip|igor",r"7-?zip"),("Notepad++",r"notepad",r"notepad\+\+|notepad-plus"),("VLC",r"videolan",r"."),("PuTTY",r"putty|simon tatham",r"putty"),("WinSCP",r"winscp|martin prikryl",r"."),("Java",r"^oracle",r"java se|jdk|jre|graalvm"),("TeamViewer",r"teamviewer",r"."),("Zoom",r"zoom",r"zoom|workplace|client")]
NUM=re.compile(r"^\d+(\.\d+){0,5}$");R={p[0]:collections.defaultdict(collections.Counter) for p in P};EX=collections.defaultdict(list)
C=[(n,re.compile(v,re.I),re.compile(q,re.I)) for n,v,q in P]
for root,_,fs in os.walk(sys.argv[1]):
  if not re.search(r"/202[4-6]/|/202[4-6]$",root): continue
  for f in fs:
    if not f.startswith("CVE-"): continue
    try: d=json.load(open(os.path.join(root,f)))
    except Exception: continue
    m=d["cveMetadata"]
    if m.get("state")!="PUBLISHED" or m.get("datePublished","")<"2024-12-29": continue
    c=d["containers"].get("cna",{})
    for n,v,q in C:
      A=[a for a in c.get("affected",[]) if v.search(a.get("vendor") or "") and q.search(a.get("product") or "")]
      if not A: continue
      r=R[n];r["cves"][m["datePublished"][:4]]+=1;r["aussteller"][m.get("assignerShortName")]+=1
      r["cvss"]["cna" if any(k.startswith("cvss") for x in c.get("metrics",[]) for k in x) else "adp" if "cvssV3_1" in json.dumps(d["containers"].get("adp",[])) else "ohne"]+=1
      for u in c.get("references",[])[:4]: r["hosts"][u["url"].split("/")[2]]+=1
      ok=True
      for a in A:
        r["produkte"][a["product"][:70]]+=1
        for x in a.get("versions",[]) or [{}]:
          if x.get("status","affected")!="affected": continue
          e=x.get("lessThan") or x.get("lessThanOrEqual")
          kind="lt" if x.get("lessThan") else "lte" if e else "einzeln"
          good=bool(e and NUM.match(e)); r["art"][kind+("" if good else "-unlesbar")]+=1; ok&=good
          if len(EX[n,kind,good])<4: EX[n,kind,good].append((m["cveId"],a["product"][:40],x.get("version"),e))
      r["ganz lesbar"][str(ok)]+=1
for n,r in R.items():
  print("##",n)
  for k,c in r.items(): print("  ",k,dict(c.most_common(9)))
  for k,v in EX.items():
    if k[0]==n: print("   bsp",k[1:],v)
print("== Einzelne")
def alle():
  for root,_,fs in os.walk(sys.argv[1]):
    if "/2026/" in root:
      for f in fs:
        if f.startswith("CVE-"):
          try: yield json.load(open(os.path.join(root,f)))
          except Exception: pass
w=collections.Counter();ed=collections.Counter()
for d in alle():
  c=d["containers"].get("cna",{});s=d["cveMetadata"].get("assignerShortName")
  for a in c.get("affected",[]):
    p=a.get("product") or ""
    if s=="mozilla" and p.startswith("Firefox") and w["f"]<8: w["f"]+=1;print(d["cveMetadata"]["cveId"],json.dumps(a)[:500])
    if s=="GitHub_M" and p=="notepad-plus-plus" and w["n"]<20: w["n"]+=1;print(d["cveMetadata"]["cveId"],json.dumps(a.get("versions"))[:160],[u["url"][:90] for u in c.get("references",[])][:2])
    if s=="microsoft" and p=="Microsoft Edge (Chromium-based)":
      for v in a["versions"]: ed[v.get("lessThan")]+=1
    if s=="microsoft" and "Teams" in p and w["t"]<14: w["t"]+=1;print(d["cveMetadata"]["cveId"],p,json.dumps(a["versions"])[:200])
print("Edge",dict(ed))
