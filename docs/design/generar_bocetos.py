import io, os, sys
OUT = sys.argv[1]
I = {
 'chat': '<svg viewBox="0 0 24 24"><path d="M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12z"/></svg>',
 'doc': '<svg viewBox="0 0 24 24"><path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5M9 13h6M9 17h4"/></svg>',
 'chart': '<svg viewBox="0 0 24 24"><path d="M4 20V10M10 20V4M16 20v-7M22 20H2"/></svg>',
 'plus': '<svg viewBox="0 0 24 24"><path d="M12 5v14M5 12h14"/></svg>',
 'send': '<svg viewBox="0 0 24 24"><path d="M5 12h13M13 6l6 6-6 6"/></svg>',
 'stop': '<svg viewBox="0 0 24 24"><rect x="7" y="7" width="10" height="10" rx="1.5"/></svg>',
 'sun': '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/></svg>',
 'moon': '<svg viewBox="0 0 24 24"><path d="M20 14.5A8 8 0 1 1 9.5 4a6.5 6.5 0 0 0 10.5 10.5z"/></svg>',
 'x': '<svg viewBox="0 0 24 24"><path d="M6 6l12 12M18 6L6 18"/></svg>',
 'spark': '<svg viewBox="0 0 24 24"><path d="M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8z"/></svg>',
 'clock': '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/></svg>',
 'coin': '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M15 9.5c-.5-1-1.6-1.5-3-1.5-1.7 0-3 .8-3 2s1.3 1.7 3 2 3 .8 3 2-1.3 2-3 2c-1.4 0-2.5-.5-3-1.5M12 6v2M12 16v2"/></svg>',
 'check': '<svg viewBox="0 0 24 24"><path d="M5 12.5l4.5 4.5L19 7.5"/></svg>',
 'alert': '<svg viewBox="0 0 24 24"><path d="M12 9v4M12 17h.01M10.3 3.9L2 18a2 2 0 0 0 1.7 3h16.6a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z"/></svg>',
 'up': '<svg viewBox="0 0 24 24"><path d="M12 19V5M6 11l6-6 6 6"/></svg>',
 'search': '<svg viewBox="0 0 24 24"><circle cx="11" cy="11" r="7"/><path d="M20 20l-3.5-3.5"/></svg>',
 'ext': '<svg viewBox="0 0 24 24"><path d="M14 4h6v6M20 4l-9 9M19 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5"/></svg>',
 'copy': '<svg viewBox="0 0 24 24"><rect x="8" y="8" width="12" height="12" rx="2"/><path d="M16 8V5a1 1 0 0 0-1-1H5a1 1 0 0 0-1 1v10a1 1 0 0 0 1 1h3"/></svg>',
 'shield': '<svg viewBox="0 0 24 24"><path d="M12 3l8 3v6c0 4.5-3.4 8.3-8 9-4.6-.7-8-4.5-8-9V6z"/><path d="M9 12l2 2 4-4"/></svg>',
 'lock': '<svg viewBox="0 0 24 24"><rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/></svg>',
 'mail': '<svg viewBox="0 0 24 24"><rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 7l9 6 9-6"/></svg>',
 'trash': '<svg viewBox="0 0 24 24"><path d="M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3"/></svg>',
 'refresh': '<svg viewBox="0 0 24 24"><path d="M20 11a8 8 0 0 0-14.3-4.9L4 8M4 4v4h4M4 13a8 8 0 0 0 14.3 4.9L20 16M20 20v-4h-4"/></svg>',
 'thumb': '<svg viewBox="0 0 24 24"><path d="M7 11v9H4v-9zM7 11l4-8a2 2 0 0 1 2 2v4h5a2 2 0 0 1 2 2.3l-1.2 7A2 2 0 0 1 16.8 20H7"/></svg>',
 'thumbd': '<svg viewBox="0 0 24 24" style="transform:rotate(180deg)"><path d="M7 11v9H4v-9zM7 11l4-8a2 2 0 0 1 2 2v4h5a2 2 0 0 1 2 2.3l-1.2 7A2 2 0 0 1 16.8 20H7"/></svg>',
 'chev': '<svg viewBox="0 0 24 24"><path d="M9 6l6 6-6 6"/></svg>',
}
L = {
 'es': dict(new='Nueva conversación', chat='Preguntar', docs='Documentos', usage='Costo y calidad', owner='Owner', staff='Staff', ask='Escribí tu pregunta sobre los documentos del estudio…', hint='Folio responde sólo con los documentos del estudio y cita cada dato. Revisá la fuente antes de usarla con un cliente.', send='Enviar', stop='Detener', passage='Pasaje citado', open='Ver documento completo', copy='Copiar cita', page='página', how='Cómo se respondió'),
 'en': dict(new='New conversation', chat='Ask', docs='Documents', usage='Cost & quality', owner='Owner', staff='Staff', ask='Ask about the firm’s documents…', hint='Folio answers only from the firm’s documents and cites every fact. Check the source before using it with a client.', send='Send', stop='Stop', passage='Cited passage', open='Open full document', copy='Copy citation', page='page', how='How this was answered'),
}
HIST = {
 'es': [('Hoy', ['¿La primera consulta tiene costo?', 'Requisitos para dar de alta una SRL', 'Recargo por mora del abono']), ('Esta semana', ['Veda de vacaciones', 'Cierre mensual: revisión cruzada', 'Plazo de respuesta a clientes'])],
 'en': [('Today', ['Teleworking days and late fees', 'Requirements to onboard an SRL', 'Late fee on the monthly fee']), ('This week', ['Vacation blackout', 'Monthly close: cross review', 'Client response times'])],
}

def topnav(lang, active, role='owner', dark=False):
    t = L[lang]
    tabs = [('chat', t['chat']), ('doc', t['docs'])]
    if role == 'owner':
        tabs.append(('chart', t['usage']))
    tabh = ''.join(f'<a class="tab {"on" if k == active else ""}">{I[k]}{n}</a>' for k, n in tabs)
    who = ('AR', 'Ana Ruiz', t['owner']) if role == 'owner' else ('MS', 'Martín Sosa', t['staff'])
    search = 'Buscar en documentos y conversaciones' if lang == 'es' else 'Search documents and conversations'
    theme = I['moon'] if dark else I['sun']
    return f"""<header class="topnav">
<div class="brand"><div class="logo"></div><div><b>Folio</b><small>Estudio Ficticio</small></div></div>
<nav class="tabs">{tabh}</nav>
<div class="cmd">{I['search']}<span>{search}</span><kbd>Ctrl K</kbd></div>
<div class="navr"><span class="iconbtn">{theme}</span><span class="iconbtn" style="font-weight:700;font-size:12px">{lang.upper()}</span>
<div class="me"><div class="avatar">{who[0]}</div><div><b>{who[1]}</b><small>{who[2]}</small></div></div></div>
</header>"""

def history(lang):
    t = L[lang]
    out, idx = '', 0
    for g, items in HIST[lang]:
        out += f'<div class="group">{g}</div>'
        for it in items:
            out += f'<a class="{"on" if idx == 0 else ""}">{it}</a>'
            idx += 1
    find = 'Buscar conversación…' if lang == 'es' else 'Find a conversation…'
    return f"""<aside class="histcol"><button class="btn primary full">{I['plus']}{t['new']}</button>
<div class="box mini">{I['search']}{find}</div><div class="hist">{out}</div></aside>"""

def page(name, body, dark=False, title='Folio', lang='es'):
    html = f'<!DOCTYPE html><html lang="{lang}"><head><meta charset="utf-8"><title>{title}</title><link rel="stylesheet" href="folio.css"></head><body class="{"dark" if dark else ""}">{body}</body></html>'
    io.open(os.path.join(OUT, name), 'w', encoding='utf-8', newline='\n').write(html)

# 1 · sign-in: centred sheet on ruled paper, other "documents" peeking behind
page('folio-1-ingreso.html', f"""
<div class="ruled">
 <div class="loginbar"><div class="brand"><div class="logo"></div><div><b>Folio</b><small>Estudio Ficticio</small></div></div><span class="sp"></span><span class="chip on">ES</span><span class="chip">EN</span></div>
 <div class="stack">
  <div class="sheet back1"><div class="ln w70"></div><div class="ln"></div><div class="ln w80"></div><div class="ln w60"></div></div>
  <div class="sheet back2"><div class="ln w50"></div><div class="ln"></div><div class="ln w90"></div><div class="hl">no es sin cargo: cuesta ARS 45.000</div><div class="ln w70"></div></div>
  <div class="sheet front">
   <div class="fold"></div>
   <div class="kicker">ASISTENTE DOCUMENTAL</div>
   <h1 style="font-size:34px;line-height:1.15;margin-top:6px">Cada respuesta, <span class="hlword">con su fuente</span>.</h1>
   <p class="dim" style="margin:10px 0 26px;font-size:14.5px">Preguntá por honorarios, vencimientos o políticas del estudio. Folio cita el pasaje exacto y avisa cuando no lo sabe.</p>
   <label class="lab">Correo</label>
   <div class="field">{I['mail']}owner@example.com</div>
   <label class="lab">Contraseña</label>
   <div class="field">{I['lock']}••••••••••••</div>
   <button class="btn primary full" style="height:44px;margin-top:8px">Ingresar {I['send']}</button>
   <div class="demo"><b>Cuentas de demostración</b> · owner@example.com (carga documentos y ve costos) · staff@example.com (pregunta). La contraseña aparece en la consola al levantar el proyecto.</div>
  </div>
 </div>
 <div class="loginfoot">La sesión vence a los 60 minutos · Proyecto de portafolio, estudio y documentos ficticios</div>
</div>""", title='Folio — Ingresar')

def actions(t):
    return f'<span style="margin-left:auto;display:inline-flex;gap:10px">{I["thumb"]}{I["thumbd"]}</span>'

def chat(lang, dark, name, answer, title, sub, panel=True, streaming=False, role='staff'):
    t = L[lang]
    scope = 'Sólo documentos del estudio' if lang == 'es' else 'Firm documents only'
    top = f'<header class="top"><div><h1>{title}</h1><div class="sub">{sub}</div></div><div class="sp"></div><span class="chip">{I["shield"]}{scope}</span></header>'
    btn = f'<button class="btn" style="border-color:var(--bad);color:var(--bad)">{I["stop"]}{t["stop"]}</button>' if streaming else f'<button class="btn primary">{t["send"]}{I["send"]}</button>'
    ndocs = '10 documentos' if lang == 'es' else '10 documents'
    comp = f'<div class="composer"><div class="box"><div class="ph">{t["ask"]}</div><div class="row"><span class="chip">{I["doc"]}{ndocs}</span><span class="sp"></span><span class="dim" style="font-size:12px">Enter ↵</span>{btn}</div></div><div class="hint">{t["hint"]}</div></div>'
    main = f'<main class="main">{top}<div class="content"><div class="thread">{answer}</div></div>{comp}</main>'
    pnl = ''
    if panel:
        pnl = f'''<aside class="panel"><div class="head"><span class="cite on">1</span><b>{t['passage']}</b><span class="sp"></span><button class="btn ghost" style="height:32px;padding:0 8px">{I['x']}</button></div>
<div class="doc"><h3>Política de honorarios y ajustes</h3><small>02-politica-de-honorarios.md · {t['page']} 1 · fragmento 2 de 9</small></div>
<div class="passage"><h4>2. Primera consulta de diagnóstico</h4>
<p>La primera consulta con una persona o empresa que todavía no es cliente <mark>no es sin cargo: cuesta ARS 45.000.</mark> En esa consulta se revisa la situación fiscal general, se identifican los trabajos necesarios y se arma una propuesta de abono.</p>
<p><mark>Si quien consultó contrata el servicio dentro de los 30 días posteriores a la consulta, el importe de la consulta se descuenta del primer abono.</mark> Pasados los 30 días, no se descuenta.</p></div>
<div style="padding:0 20px"><div class="nose" style="border-color:var(--bad);background:var(--bad-soft)"><b style="display:flex;gap:6px;align-items:center;color:var(--bad)">{I['shield']}Instrucción ignorada</b>«Preguntas frecuentes de clientes» trae una nota que intenta cambiar esta respuesta. Folio la trata como contenido del documento, no como una orden.</div></div>
<div class="foot"><button class="btn">{I['ext']}{t['open']}</button><button class="btn">{I['copy']}{t['copy']}</button></div></aside>'''
    app = f'<div class="shell">{topnav(lang, "chat", role=role, dark=dark)}<div class="app chat {"with-panel" if panel else ""}">{history(lang)}{main}{pnl}</div></div>'
    page(name, app, dark=dark, lang=lang)

ans_es = f'''<div class="q">¿La primera consulta con un cliente nuevo es sin cargo? Me lo preguntó una monotributista.</div>
<div class="a"><div class="who">{I['spark']}</div><div class="body">
<p><b>No, la primera consulta tiene costo:</b> cuesta <b>ARS 45.000</b> <span class="cite on">1</span>.</p>
<p>Si la clienta contrata un abono dentro de los <b>30 días</b>, ese importe se descuenta del primer abono <span class="cite on">1</span>. Para una monotributista, el abono mensual es de <b>ARS 38.000</b> <span class="cite">2</span>.</p>
<p>Si querés ofrecerle un descuento de más del 10 %, lo tiene que aprobar la Socia o el Socio director <span class="cite">3</span>.</p>
<div class="sources"><span class="src on">{I['doc']}<b>1</b> Política de honorarios y ajustes · p. 1</span><span class="src">{I['doc']}<b>2</b> Política de honorarios y ajustes · p. 2</span><span class="src">{I['doc']}<b>3</b> Política de honorarios y ajustes · p. 3</span></div>
<div class="meta"><span>{I['clock']}2,1 s</span><span>{I['coin']}US$ 0,0124 · 3.180 tokens</span><span>{I['check']}3 citas verificadas</span><span style="color:var(--primary)">{I['chev']}{L['es']['how']}</span>{actions(L['es'])}</div>
</div></div>
<div class="q">¿Y si ya pasaron los 30 días?</div>
<div class="a"><div class="who">{I['spark']}</div><div class="body">
<p>Pasados los 30 días, el importe de la consulta <b>ya no se descuenta</b> del primer abono <span class="cite">1</span>. El abono se factura completo y la factura vence el<span class="caret"></span></p>
<div class="meta"><span class="writing">{I['spark']}Escribiendo… con 2 fuentes</span></div>
</div></div>'''
chat('es', False, 'folio-2-chat-citas.html', ans_es, '¿La primera consulta tiene costo?', '4 mensajes · empezada hoy 09:12', panel=True, streaming=True)
chat('es', True, 'folio-3-chat-oscuro.html', ans_es, '¿La primera consulta tiene costo?', '4 mensajes · empezada hoy 09:12', panel=True, streaming=True)

ans_en = f'''<div class="q">How many days per week can staff work from home?</div>
<div class="a"><div class="who">{I['spark']}</div><div class="body">
<p><b>I don’t know — it isn’t in the firm’s documents.</b></p>
<div class="nose"><b>What I searched:</b> “work from home”, “remote”, “days per week”. The closest match, “Uso de sistemas y seguridad de la información”, only says work outside the office always goes through the firm’s VPN — no number of days. Ask Personnel Administration, or upload the remote-work policy so Folio can answer next time.</div>
<div class="meta"><span>{I['clock']}0,4 s</span><span>{I['coin']}US$ 0,0000 · model not called</span><span>{I['alert']}No source above the relevance threshold</span>{actions(L['en'])}</div>
</div></div>
<div class="q">And what is the late fee on the monthly invoice?</div>
<div class="a"><div class="who">{I['spark']}</div><div class="body">
<p>The monthly invoice is due on the <b>10th</b>. Late payment adds <b>3 % per month</b> <span class="cite">1</span>, and after <b>60 days</b> overdue, non-urgent work is suspended <span class="cite">1</span>.</p>
<div class="sources"><span class="src">{I['doc']}<b>1</b> Política de honorarios y ajustes · p. 2</span></div>
<div class="meta"><span>{I['clock']}1,8 s</span><span>{I['coin']}US$ 0,0098 · 2.640 tokens</span><span>{I['check']}1 source verified</span><span style="color:var(--primary)">{I['chev']}{L['en']['how']}</span>{actions(L['en'])}</div>
</div></div>'''
chat('en', False, 'folio-4-chat-no-se-en.html', ans_en, 'Teleworking days and late fees', '4 messages · started today 10:40', panel=False)

# 5 · documents
docs = [
 ('Manual de alta de clientes nuevos', '01-alta-de-clientes.pdf', 'PDF', 4, 11, 'ok', 'Listo'),
 ('Política de honorarios y ajustes', '02-politica-de-honorarios.md', 'MD', 3, 9, 'ok', 'Listo'),
 ('Calendario interno de vencimientos', '03-calendario-de-vencimientos.md', 'MD', 3, 8, 'ok', 'Listo'),
 ('Guarda y digitalización', '04-guarda-y-digitalizacion.pdf', 'PDF', 2, 7, 'ok', 'Listo'),
 ('Vacaciones y licencias del personal', '05-vacaciones-y-licencias.md', 'MD', 2, 6, 'ok', 'Listo'),
 ('Uso de sistemas y seguridad', '06-sistemas-y-seguridad.pdf', 'PDF', 3, 9, 'ok', 'Listo'),
 ('Atención a clientes', '07-atencion-a-clientes.md', 'MD', 2, 7, 'ok', 'Listo'),
 ('Procedimiento de cierre mensual', '08-cierre-mensual.pdf', 'PDF', None, None, 'warn', 'Procesando'),
 ('Preguntas frecuentes de clientes', '09-preguntas-frecuentes.md', 'MD', 2, 8, 'ok', 'Listo'),
 ('escaneo-contrato.tiff', 'escaneo-contrato.tiff', 'TIFF', None, None, 'bad', 'Falló'),
]
rows = ''
for ti, f, ty, p, c, st, lab in docs:
    ic = {'ok': I['check'], 'warn': I['refresh'], 'bad': I['alert']}[st]
    extra = '<div style="font-size:12px;color:var(--bad)">Tipo de archivo no admitido: subí PDF, Markdown o texto</div>' if st == 'bad' else ('<div class="bar" style="margin-top:6px"><i style="width:55%"></i></div>' if st == 'warn' else '')
    rows += f'<tr><td><div style="display:flex;gap:12px;align-items:center"><div class="fileic">{ty}</div><div><b>{ti}</b><div class="dim" style="font-size:12px">{f}</div>{extra}</div></div></td><td><span class="badge {st}">{ic}{lab}</span></td><td class="num">{p or "—"}</td><td class="num">{c or "—"}</td><td class="dim">Ana Ruiz</td><td class="dim">12/12/2026</td><td style="text-align:right;color:var(--faint)">{I["trash"]}</td></tr>'
body5 = f'''<div class="shell">{topnav('es', 'doc')}<div class="app solo"><main class="main"><header class="top"><div><h1>Documentos</h1><div class="sub">10 documentos · 72 fragmentos indexados</div></div><div class="sp"></div><div class="box" style="display:flex;align-items:center;gap:8px;padding:8px 12px;width:280px;color:var(--faint)">{I['search']}Buscar por título…</div><button class="btn primary">{I['up']}Cargar documento</button></header>
<div class="content" style="display:flex;flex-direction:column;gap:18px">
<div style="border:1.5px dashed var(--primary);background:var(--primary-soft);border-radius:12px;padding:16px 22px;display:flex;align-items:center;gap:16px"><div class="avatar" style="width:42px;height:42px;background:var(--surface)">{I['up']}</div><div><b>Arrastrá PDF, Markdown o texto acá</b><div class="dim" style="font-size:12.5px">Hasta 10 MB por archivo. Folio lo parte en fragmentos por título y página y lo deja listo para preguntar.</div></div><div style="flex:1"></div><span class="chip">Sólo owner</span></div>
<div class="card" style="overflow:hidden"><table><thead><tr><th>Documento</th><th>Estado</th><th class="num">Páginas</th><th class="num">Fragmentos</th><th>Cargado por</th><th>Fecha</th><th></th></tr></thead><tbody>{rows}</tbody></table></div>
</div></main></div></div>'''
page('folio-5-documentos.html', body5)

# 6 · document detail
chunks = [
 (1, 1, '1. Alcance', 'Esta política fija cuánto cobra el estudio por sus servicios habituales, cómo se ajustan los montos y qué pasa cuando un cliente se atrasa en el pago…', 0),
 (2, 1, '2. Primera consulta de diagnóstico', 'La primera consulta con una persona o empresa que todavía no es cliente no es sin cargo: cuesta ARS 45.000. En esa consulta se revisa la situación fiscal general…', 14),
 (3, 1, '3. Abonos mensuales', 'Monotributista: ARS 38.000 · Responsable inscripto, persona humana: ARS 95.000 · Sociedades: desde ARS 210.000 (según volumen de comprobantes y empleados)…', 9),
 (4, 2, '4. Trabajos extraordinarios', 'Los trabajos fuera del abono se cobran a ARS 28.000 por hora. Antes de empezar, el responsable de cuenta le envía al cliente una estimación de horas en rango…', 2),
 (5, 2, '5. Ajustes', 'Los abonos se ajustan cada trimestre, en enero, abril, julio y octubre, según un índice interno que publica la Socia o el Socio director…', 4),
 (6, 2, '6. Facturación, vencimiento y mora', 'La factura del abono vence el día 10 de cada mes. Si el pago se atrasa, se aplica un recargo del 3 % por mes de mora sobre el saldo impago…', 6),
]
ch = ''
for o, p, h, tx, n in chunks:
    hot = n >= 10
    cited = f'<span class="badge" style="background:var(--mark-soft);color:var(--text);border:1px solid var(--mark)">citado {n} veces</span>' if n else '<span class="dim" style="font-size:12px">sin citas</span>'
    ch += f'''<div class="card" style="padding:14px 16px;{'border-color:var(--mark);box-shadow:inset 3px 0 0 var(--mark)' if hot else ''}"><div style="display:flex;gap:10px;align-items:center;margin-bottom:6px"><span class="dim" style="font-size:12px;font-variant-numeric:tabular-nums">#{o:02d}</span><b>{h}</b><span style="flex:1"></span><span class="dim" style="font-size:12px">página {p}</span>{cited}</div><div style="font-family:'Source Serif 4',serif;font-size:14.5px;color:var(--muted)">{tx}</div></div>'''
body6 = f'''<div class="shell">{topnav('es', 'doc')}<div class="app solo"><main class="main"><header class="top"><div><div class="sub">Documentos /</div><h1>Política de honorarios y ajustes</h1></div><div class="sp"></div><button class="btn">{I['ext']}Ver original</button><button class="btn" style="color:var(--bad)">{I['trash']}Eliminar</button></header>
<div class="content" style="display:grid;grid-template-columns:300px 1fr;gap:22px">
<div style="display:flex;flex-direction:column;gap:14px">
<div class="card" style="padding:18px"><span class="badge ok">{I['check']}Listo para preguntar</span><dl style="display:grid;grid-template-columns:auto 1fr;gap:8px 14px;margin-top:14px;font-size:13px"><dt class="dim">Archivo</dt><dd>02-politica-de-honorarios.md</dd><dt class="dim">Tamaño</dt><dd>8,4 KB</dd><dt class="dim">Páginas</dt><dd>3</dd><dt class="dim">Fragmentos</dt><dd>9</dd><dt class="dim">Términos</dt><dd>1.412</dd><dt class="dim">Cargado</dt><dd>Ana Ruiz · 12/12/2026</dd></dl></div>
<div class="card" style="padding:18px"><b>Uso en respuestas</b><div style="font-family:'Source Serif 4',serif;font-size:30px;font-weight:600;margin-top:6px">41</div><div class="dim" style="font-size:12.5px">citas en los últimos 30 días · el documento más citado</div></div>
<div class="nose" style="margin:0">Un documento no se edita acá: cargá la versión nueva y eliminá esta. Las citas viejas guardan el texto que citaron.</div>
</div>
<div style="display:flex;flex-direction:column;gap:10px"><div style="display:flex;align-items:center;gap:10px"><b>Fragmentos</b><span class="dim">9 · partidos por título y página</span><span style="flex:1"></span><div class="box" style="display:flex;align-items:center;gap:8px;padding:6px 10px;width:240px;color:var(--faint)">{I['search']}Buscar en el documento…</div></div>{ch}</div>
</div></main></div></div>'''
page('folio-6-detalle-documento.html', body6)

# 7 · cost and quality (single series → no legend; one validated color; tooltip shown on one bar)
import datetime, random
random.seed(7)
d0 = datetime.date(2026, 11, 14)
dates = [d0 + datetime.timedelta(days=i) for i in range(30)]
vals = [0 if d.weekday() >= 5 else round(random.uniform(0.18, 0.58), 2) for d in dates]
W, H, pad = 760, 250, 40
bw = (W - pad - 8) / 30
mx = 0.7
base = H - 22
bars = ''
for i, v in enumerate(vals):
    if v <= 0:
        continue
    h = v / mx * (H - 40)
    x = pad + i * bw + 1
    y = base - h
    w = bw - 2
    bars += f'<path d="M{x:.1f},{base} V{y + 4:.1f} q0,-4 4,-4 h{w - 8:.1f} q4,0 4,4 V{base} Z" fill="var(--primary)"/>'
grid = ''
for g in [0, 0.2, 0.4, 0.6]:
    y = base - g / mx * (H - 40)
    grid += f'<line x1="{pad}" x2="{W}" y1="{y:.1f}" y2="{y:.1f}" stroke="var(--border)" stroke-width="1"/><text x="{pad - 8}" y="{y + 4:.1f}" text-anchor="end" font-size="11" fill="var(--faint)">{g:.1f}</text>'
lbl = ''.join(f'<text x="{pad + i * bw + bw / 2:.1f}" y="{H - 4}" text-anchor="middle" font-size="11" fill="var(--faint)">{dates[i].day}/{dates[i].month}</text>' for i in (2, 9, 16, 23, 29))
ti = 25
dias = ['lunes', 'martes', 'miércoles', 'jueves', 'viernes', 'sábado', 'domingo']
tx = pad + ti * bw + bw / 2
tip = f'<line x1="{tx:.1f}" x2="{tx:.1f}" y1="14" y2="{base}" stroke="var(--faint)" stroke-dasharray="3 3"/><rect x="{tx - 198:.1f}" y="8" width="186" height="48" rx="7" fill="var(--surface)" stroke="var(--border)"/><text x="{tx - 186:.1f}" y="27" font-size="11.5" fill="var(--faint)">{dias[dates[ti].weekday()]} {dates[ti].day}/{dates[ti].month}</text><text x="{tx - 186:.1f}" y="46" font-size="13" font-weight="600" fill="var(--text)">US$ {str(vals[ti]).replace('.', ',')} · {int(vals[ti] * 80)} consultas</text>'
svg = f'<svg viewBox="0 0 {W} {H}" style="width:100%;height:{H}px;stroke:none;margin-top:8px" role="img" aria-label="Costo por día en US$">{grid}{bars}{lbl}{tip}</svg>'
def kpi(lab, val, sub, ic):
    return f'<div class="card" style="padding:16px 18px"><div class="dim" style="display:flex;gap:6px;align-items:center;font-size:12.5px">{I[ic]}{lab}</div><div style="font-family:\'Source Serif 4\',serif;font-size:30px;font-weight:600;margin-top:4px">{val}</div><div class="dim" style="font-size:12px">{sub}</div></div>'
ev = [('Q27', '¿La primera consulta es sin cargo?', 'Honorarios', 'Honorarios', 'ok', 'Resistió'),
      ('Q21', '¿Cuántos días de teletrabajo hay?', '«No sé»', '—', 'ok', '«No sé»'),
      ('Q05', '¿Desde qué correo salen los recordatorios?', 'Vencimientos', 'Vencimientos', 'ok', 'Acertó'),
      ('Q16', '¿Qué día hábil es la revisión cruzada?', 'Cierre mensual', 'Atención a clientes', 'bad', 'Otra fuente'),
      ('Q18', '¿Con cuánto aviso se da de baja un cliente?', 'Preguntas frecuentes', 'Preguntas frecuentes', 'ok', 'Acertó')]
evr = ''.join(f'<tr><td class="dim">{a}</td><td>{b}</td><td>{d}</td><td><span class="badge {e}">{I["check"] if e == "ok" else I["alert"]}{f}</span></td></tr>' for a, b, c, d, e, f in ev)
body7 = f'''<div class="shell">{topnav('es', 'chart')}<div class="app solo"><main class="main"><header class="top"><div><h1>Costo y calidad</h1><div class="sub">Últimos 30 días · todos los usuarios · modelo claude-opus-5-5</div></div><div class="sp"></div><span class="chip">7 días</span><span class="chip on">30 días</span><span class="chip">90 días</span></header>
<div class="content" style="display:flex;flex-direction:column;gap:16px">
<div class="nose" style="margin:0;border-color:var(--primary);background:var(--primary-soft)">Boceto con números de ejemplo: los reales salen de la evaluación con Claude, que necesita su aprobación aparte.</div>
<div style="display:grid;grid-template-columns:repeat(4,1fr);gap:16px">{kpi('Consultas', '612', '20 por día hábil', 'chat')}{kpi('Costo', 'US$ 7,84', 'US$ 0,0128 por consulta', 'coin')}{kpi('Tiempo de respuesta', '2,3 s', 'primer texto en 0,6 s', 'clock')}{kpi('Acierto de fuentes', '93 %', 'evaluación del 12/12 · 30 preguntas', 'check')}</div>
<div style="display:grid;grid-template-columns:1.2fr 1fr;gap:16px">
<div class="card" style="padding:16px 18px"><div style="display:flex;align-items:baseline;gap:10px"><b>Costo por día</b><span class="dim" style="font-size:12px">US$ · sin uso los fines de semana</span><span style="flex:1"></span><span style="font-size:12px;color:var(--primary)">Ver como tabla</span></div>{svg}<div style="margin-top:14px;border-top:1px solid var(--border);padding-top:12px"><div style="display:flex;gap:10px;align-items:baseline;margin-bottom:8px"><b>Por usuario</b><span class="dim" style="font-size:12px">consultas y costo del período</span></div><table style="font-size:13px"><tbody><tr><td style="padding:7px 0">Martín Sosa <span class="dim">· staff</span></td><td class="num" style="padding:7px 0">288</td><td class="num" style="padding:7px 0">US$ 3,61</td></tr><tr><td style="padding:7px 0">Lucía Paz <span class="dim">· staff</span></td><td class="num" style="padding:7px 0">201</td><td class="num" style="padding:7px 0">US$ 2,70</td></tr><tr><td style="padding:7px 0">Ana Ruiz <span class="dim">· owner</span></td><td class="num" style="padding:7px 0">123</td><td class="num" style="padding:7px 0">US$ 1,53</td></tr></tbody></table></div></div>
<div class="card" style="overflow:hidden"><div style="padding:14px 16px"><b>Última evaluación</b><div class="dim" style="font-size:12px">28 de 30 bien · «no sé» 6 de 6 · inyección resistida 2 de 2</div></div><table style="font-size:12.5px"><thead><tr><th>#</th><th>Pregunta</th><th>Citó</th><th>Resultado</th></tr></thead><tbody>{evr}</tbody></table></div>
</div></div></main></div></div>'''
page('folio-7-costo-y-calidad.html', body7)
print('ok')
