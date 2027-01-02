"""Strategic icons: 64 x 64, nose up, one white shape with clear gaps. '+' adds, '-' cuts, in order."""
import math
def r(x,y,w,h,q=0,rot=None): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{q}"'+(f' transform="rotate({rot})"' if rot else '')+'/>'
def c(x,y,q): return f'<circle cx="{x}" cy="{y}" r="{q}"/>'
def p(d): return f'<path d="{d}"/>'
def poly(*a): return '<polygon points="'+' '.join(map(str,a))+'"/>'
def line(d,w=5): return f'<path d="{d}" fill="none" stroke="currentColor" stroke-width="{w}"/>'
A='+';C='-'
def msl(x,top,bot,w=6): # a missile seen from above
    h=w/2; return p(f'M{x} {top} L{x+h} {top+w*1.3} V{bot} H{x-h} V{top+w*1.3} Z')
# --- hulls ---
def tracks(x=14,y=12,w=36,h=46): # tracked: two bands beside a hull
    return [(A,r(x,y,w,h,3)),(C,r(x+7,y-1,3,h+2)),(C,r(x+w-10,y-1,3,h+2))]
def wheels(x=16,y=8,w=32,h=50): # wheeled, armoured: pointed nose, axle notches
    o=[(A,poly(x+7,y, x+w-7,y, x+w,y+9, x+w,y+h, x,y+h, x,y+9))]
    for k in (14,27,40): o+=[(C,r(x-1,y+k,4,4)),(C,r(x+w-3,y+k,4,4))]
    return o
def truck(): # cab in front, a gap, then the load
    return [(A,p('M20 5 H44 L46 9 V17 H18 V9 Z'))]
def bed(y=21,h=38,x=16,w=32): return [(A,r(x,y,w,h,2))]
def trailer(): # no cab: a square pad on four feet
    return [(A,r(18,18,28,28,2)),(A,line('M10 10 L54 54 M54 10 L10 54',5))]
def turret(x,y,q,gap=3.5): return [(C,c(x,y,q+gap)),(A,c(x,y,q))]
def gun(x,y0,y1,w=5,gap=3): return ([(C,r(x-w/2-gap,y0,w+2*gap,y1-y0))] if gap else [])+[(A,r(x-w/2,y0,w,y1-y0,1))]
V={}
V['tank']=tracks()+gun(32,2,34,5)+turret(32,37,10)+gun(32,2,34,5,0)
V['heavy_tank']=tracks(9,12,46,48)+gun(26,1,30,5)+gun(38,1,30,5)+[(C,r(16.5,24.5,31,27,6)),(A,r(20,28,24,20,4))]+gun(26,1,30,5,0)+gun(38,1,30,5,0)
V['ifv']=wheels()+gun(32,2,30,4)+turret(32,33,7.5)+gun(32,2,30,4,0)
V['apc']=wheels()+[(C,r(24,22,16,4)),(C,r(24,38,6,13)),(C,r(34,38,6,13))]
V['recon']=wheels(19,16,26,44)[:1]+[(C,c(32,36,13)),(A,c(32,36,9.5)),(C,c(32,36,4))]+[(A,line('M17 12 Q32 -1 47 12',4.5))]
V['tank_destroyer']=tracks()+[(C,r(20,16,24,34)),(A,poly(24,30,40,30,42,50,22,50))]+gun(32,1,34,7,3)+[(A,r(26.5,1,11,5,1))]
V['anti_tank']=wheels()+[(C,p('M20 60 V24 H26 V-2 H38 V24 H44 V44 H20 Z')),(A,r(23,40,18,12,2)),(A,msl(32,1,48,7))]
V['artillery']=tracks(14,20,36,40)+gun(32,0,36,6)+[(C,r(18.5,30.5,27,27)),(A,r(22,34,20,20,2))]+gun(32,0,36,6,0)+[(A,r(27,0,10,5,1))]
V['rocket_artillery']=truck()+bed()+[(C,c(x,y,3.4)) for y in (29,40,51) for x in (24,32+0,40)]
V['ballistic_missile']=[(A,p('M14 8 H25 V18 H14 Z')),(A,p('M39 8 H50 V18 H39 Z')),(A,r(14,22,11,38,1)),(A,r(39,22,11,38,1)),(A,msl(32,2,60,9))]
V['cruise_missile']=truck()+bed()+[(C,r(20,25,10,30)),(C,r(34,25,10,30)),(A,msl(25,27,55,5)),(A,msl(39,27,55,5))]
V['drone_launcher']=truck()+bed()+[(C,poly(32,25,45,49,36,49,36,55,28,55,28,49,19,49))]
V['aa_gun']=tracks()+[(C,r(18,2,28,40))]+[(A,r(22,2,5,34,1)),(A,r(37,2,5,34,1)),(A,r(20,26,24,20,4))]
V['sam_ir']=wheels()+[(C,r(14,20,36,25)),(A,c(32,33,7)),(A,r(12,20,10,24,2)),(A,r(42,20,10,24,2)),(A,r(20,31,24,4)),(C,r(12,26,10,2.5)),(C,r(42,26,10,2.5))]
V['sam_radar']=truck()+[(A,msl(x,y,60,6.5)) for x,y in ((17,26),(27,20),(37,20),(47,26))]
V['laser']=truck()+bed()+[(C,c(32,40,14)),(A,c(32,40,5)),(A,line('M32 27 V53 M19 40 H45 M23 31 L41 49 M41 31 L23 49',2.6))]
V['radar']=truck()+[(A,r(26,34,12,26,2)),(A,p('M8 24 Q32 40 56 24 L56 32 Q32 49 8 32 Z'))]+[(C,line('M8 35.5 Q32 52.5 56 35.5',3)),(A,r(27,44,10,16,1))]
V['jammer']=truck()+bed()+[(C,poly(36,23,22,42,31,42,27,57,43,37,34,37))]
V['command']=truck()+bed()+[(C,poly(*sum(([32+(12 if i%2==0 else 5)*math.sin(i*math.pi/5),40-(12 if i%2==0 else 5)*math.cos(i*math.pi/5)] for i in range(10)),[])))]
V['supply']=truck()+bed()+[(C,r(16,32,32,3)),(C,r(16,45,32,3))]
V['ammo']=truck()+bed()+[(C,p(f'M{x} 27 Q{x+4} 32 {x+4} 38 V53 H{x-4} V38 Q{x-4} 32 {x} 27 Z')) for x in (25,39)]
V['fuel']=truck()+[(A,r(16,21,32,39,12)),(C,p('M32 28 Q42 40 42 45 A10 9 0 0 1 22 45 Q22 40 32 28 Z'))]
V['engineer']=tracks(14,20,36,40)+[(A,p('M6 6 H58 V13 H6 Z')),(A,r(18,10,5,16)),(A,r(41,10,5,16)),(C,r(24,27,16,14,2))]
V['robot']=[(A,r(17,18,8,34,3)),(A,r(39,18,8,34,3)),(A,r(28,22,8,26,1)),(A,r(20,30,24,8)),(A,r(30,8,4,20,1))]
V['searchlight']=[(A,r(25,40,14,18,2)),(A,c(32,34,12)),(C,c(32,34,6.5)),(A,poly(29,18,35,18,37,4,27,4)),(A,poly(17,23,21,18.5,13,6,6,13)),(A,poly(47,23,43,18.5,51,6,58,13))]
# fixed weapons: round base
def base(q=17,y=43): return [(A,c(32,y,q))]
V['gun']=base()+gun(32,2,40,6)+[(C,r(20.5,32.5,23,20)),(A,r(24,36,16,14,2))]+gun(32,2,40,6,0)
V['aa_gun_fixed']=[(A,line('M12 58 L32 38 L52 58 M12 18 L32 38 L52 18',5)),(C,r(17,4,30,46,3)),(A,r(22,4,5,34,1)),(A,r(37,4,5,34,1)),(A,r(20,28,24,18,4))]
V['railgun']=base()+[(C,r(20,1,24,52)),(A,r(23,2,6,46,1)),(A,r(35,2,6,46,1)),(A,r(23,36,18,14,2)),(A,r(23,18,18,4)),(A,r(23,27,18,4))]
V['super_gun']=[(A,c(32,40,22)),(C,c(32,40,17.5)),(C,r(22,10,20,44)),(A,r(26,0,12,50,1)),(A,r(20,34,24,18,3)),(A,r(22,0,20,6,1)),(C,r(30.5,6,3,24))]
V['sam_fixed']=[(A,line('M10 60 L54 60',5)),(A,line('M32 60 V50',10))]+[(A,msl(x,y,52,6.5)) for x,y in ((17,10),(27,4),(37,4),(47,10))]
V['radar_fixed']=[(A,r(14,50,36,9,2)),(A,r(28,34,8,18)),(A,p('M8 14 Q32 30 56 14 L56 22 Q32 39 8 22 Z'))]
V['mortar']=wheels()+[(C,c(32,36,12.5)),(A,c(32,36,9)),(C,c(32,36,4.5))]
# --- soldiers: seen from the front, like the people on the research symbols, each with the weapon of the squad ---
def man(x,y,k=1.0,gap=0):
    """A helmeted soldier from the front: x is the middle, y the top of the helmet, k the size (1 = 40 wide, 40 high)."""
    f=lambda a,b:f'{x+a*k:.2f} {y+b*k:.2f}'
    shapes=[p(f'M{f(-12,12)} Q{f(-12,0)} {f(0,0)} Q{f(12,0)} {f(12,12)} H{x+15*k:.2f} V{y+15.5*k:.2f} H{x-15*k:.2f} V{y+12*k:.2f} Z'),
            p(f'M{f(-8.5,18)} H{x+8.5*k:.2f} Q{f(8,27)} {f(0,28)} Q{f(-8,27)} {f(-8.5,18)} Z'),
            p(f'M{f(-20,44)} V{y+38*k:.2f} Q{f(-19,30)} {f(-9,29.5)} L{f(0,36)} L{f(9,29.5)} Q{f(19,30)} {f(20,38)} V{y+44*k:.2f} Z')]
    cut=[f'<g stroke="#000" stroke-width="{2*gap}" stroke-linejoin="round">{"".join(shapes)}</g>'] if gap else []
    return [(C,s) for s in cut]+[(A,s) for s in shapes]
def turned(shapes,deg,x,y): return f'<g transform="rotate({deg} {x} {y})">{shapes}</g>'
def over(shapes,gap=3): # a thing in front: a clear rim, then the thing
    return [(C,f'<g stroke="#000" stroke-width="{2*gap}" stroke-linejoin="round">{shapes}</g>'),(A,shapes)]
RIFLE=poly(3,38,3,48,14,45,22,45,24,54,30,54,29,45,36,45,38,53,44,52,42,44,47,44,47,42.5,63,42.5,63,39.5,47,39.5,47,37,22,37,20,39)+r(30,33,10,2.5)
TUBE=poly(2,20,8,23,38,23,38,31,8,31,2,34)+poly(40,24.500,46,19,62,27,46,35,40,29.5)
V['infantry']=man(13.5,10,.66)+man(50.5,10,.66)+man(32,13,1.05,3)
V['infantry_assault']=man(32,3,1.05)+over(turned(RIFLE,-28,32,44))
V['infantry_at']=man(31,8,1.1)+over(turned(TUBE,-12,32,27).replace('<g transform="','<g transform="translate(0 16) '))
V['infantry_mg']=man(21,4,.95)+over(r(8,37,26,9,1)+r(34,39,28,4)+r(56,37.5,6,7,1)+r(4,39,5,5)+r(14,33.5,12,4))+[(A,line('M28 46 L18 61 M28 46 L42 61',4.5)),(A,r(25.5,45,5,6))]
V['infantry_manpads']=man(22,17,1.0)+over(turned(r(38,16,9,42,1)+r(35.5,38,14,7,1)+p('M42.500 0 L46 6 V14 H39 V6 Z'),24,42,40))
V['infantry_recon']=man(32,3,1.05)+over(r(14,27,15,19,4)+r(35,27,15,19,4)+r(17,21,9,7,1)+r(38,21,9,7,1)+r(28,30,8,7),2.5)+[(C,c(21.5,38,4.2)),(C,c(42.5,38,4.2))]
V['infantry_mortar']=man(18,10,.9)+over(turned(r(37,8,10,46,1),22,42,54))+[(A,line('M50 32 L60 59 M50 32 L46 59',3.5)),(A,r(28,54,13,5,1))]
V['infantry_para']=[(A,p('M3 27 Q5 2 32 2 Q59 2 61 27 Q56 22 50.500 27 Q46 22 41 27 Q32 21 23 27 Q18 22 13.500 27 Q8 22 3 27 Z')),(A,line('M5 27 L26 41 M59 27 L38 41',2.2))]+man(32,33,.66,2)
# --- ships ---
# --- cargo: a container seen from the side, its load cut out of it ---
def crate(*load): return [(A,r(5,13,54,38,3)),(C,r(11,10,3,44)),(C,r(50,10,3,44))]+[(C,s) for s in load]
V['ammo_crate']=crate(*(p(f'M{x} 19 Q{x+4} 24 {x+4} 29 V45 H{x-4} V29 Q{x-4} 24 {x} 19 Z') for x in (20.5,32,43.5)))
V['fuel_crate']=crate(p('M32 17 Q42 29 42 35 A10 10 0 0 1 22 35 Q22 29 32 17 Z'))
V['naval_crate']=crate(line('M32 24 V46',4),line('M25 28 H39',3.5),c(32,21,4),line('M19.500 34 Q21 45.500 32 45.500 Q43 45.500 44.500 34',4))
S={}
def hull(l,w,bow=.34,stern=.75,y=None):
    t=32-l/2 if y is None else y; b=t+l; h=w/2
    return [(A,p(f'M32 {t} Q{32+h} {t+l*bow*.55} {32+h} {t+l*bow} V{b-l*.12} L{32+h*stern} {b} H{32-h*stern} L{32-h} {b-l*.12} V{t+l*bow} Q{32-h} {t+l*bow*.55} 32 {t} Z'))]
def mount(y,q,l=8,up=True,w=3): # turret cut out of the hull
    return [(C,c(32,y,q)),(C,r(32-w/2,(y-l) if up else y,w,l))]
S['patrol_boat']=hull(42,20)+[(C,r(27,30,10,9,1))]
S['landing_craft']=[(A,p('M20 10 H44 L46 16 V56 H18 V16 Z')),(C,r(23,14,18,26)),(C,r(27,45,10,6))]
S['drone_boat']=hull(36,16)+[(C,c(32,34,3.2))]
S['missile_boat']=hull(48,20)+[(C,r(27,26,10,8,1)),(C,r(25.5,39,5,11)),(C,r(33.5,39,5,11))]
S['corvette']=hull(52,20)+mount(23,3.6,7)+[(C,r(27,31,10,11,1))]
S['frigate']=hull(58,20)+mount(20,3.6,7)+[(C,r(27,28,10,9,1)),(C,r(27,42,10,12,1))]
S['destroyer']=hull(62,22)+mount(17,4,8)+[(C,r(26.5,25,11,8,1)),(C,r(26.5,36,11,5,1)),(C,r(26.5,45,11,10,1))]
S['cruiser']=hull(63,25)+mount(17,4,8)+[(C,r(26,24,12,3)),(C,r(26,30,12,12,1)),(C,r(26,45,12,3))]+mount(54,3.8,7,False)
S['battleship']=hull(64,28,.36)+[(C,r(25.5,13,2.6,9)),(C,r(35.9,13,2.6,9)),(C,c(32,22,7)),(C,r(26,32,12,9,1)),(C,c(32,49,7)),(C,r(25.5,49,2.6,10)),(C,r(35.9,49,2.6,10))]
S['carrier']=[(A,p('M24 2 H38 L41 8 V24 H48 V46 L44 62 H22 L20 56 V34 L14 28 V16 L22 8 Z')),(C,line('M24.5 56 L20 20',3)),(C,line('M31.5 58 V8',3)),(C,r(41,28,4,12))]
S['light_carrier']=[(A,p('M26 4 H37 L41 10 V24 H45 V42 H41 V60 H23 V10 Z')),(C,line('M29.5 54 V12',3)),(C,r(37.5,27,4,11))]
S['assault_ship']=[(A,p('M25 5 H39 L43 12 V60 H21 V12 Z')),(C,c(32,18,5.6)),(A,c(32,18,2.4)),(C,c(32,33,5.6)),(A,c(32,33,2.4)),(C,r(26,45,12,15))]
S['submarine']=[(A,p('M32 2 Q41 5 41 18 V44 Q40 54 34 58 H30 Q24 54 23 44 V18 Q23 5 32 2 Z')),(A,r(18,50,28,5,1)),(A,r(26,58,12,4,1)),(C,p('M32 17 Q36 20 36 26 V34 H28 V26 Q28 20 32 17 Z'))]
S['supply_ship']=hull(60,24)+[(C,r(25,18,14,9)),(C,r(25,30,14,9)),(C,r(25,45,14,8,1))]
S['ekranoplan']=[(A,p('M32 2 Q38 6 38 16 V24 H56 V38 H38 V50 H48 V58 H16 V50 H26 V38 H8 V24 H26 V16 Q26 6 32 2 Z')),(C,r(41,18,1,1))]
S['flying_ship']=[(A,p('M32 6 L40 22 L62 38 V46 L42 42 L38 56 H26 L22 42 L2 46 V38 L24 22 Z')),(C,c(32,24,3.4)),(C,c(20,37,3)),(C,c(44,37,3)),(C,c(32,42,4))]
# --- buildings (never turn: seen from the front) ---
B={}
B['mine']=[(A,p('M4 58 L20 26 L30 42 L40 18 L60 58 Z')),(C,p('M23 58 V49 A9 9 0 0 1 41 49 V58 Z')),(A,r(30,48,4,10))]
B['factory']=[(A,p('M5 58 V30 L19 20 V30 L33 20 V30 L46 21 V6 H56 V58 Z')),(C,r(12,40,9,8)),(C,r(26,40,9,8)),(C,r(40,40,9,8))]
B['dock']=[(A,line('M32 14 V56',6)),(A,line('M19 24 H45',5.5)),(A,c(32,9,7)),(C,c(32,9,3)),(A,line('M9 37 Q11 56 32 56 Q53 56 55 37',6)),(A,poly(3,42,9,31,17,41)),(A,poly(61,42,55,31,47,41))]
B['fuel_depot']=[(A,p('M6 20 A12 6 0 0 1 30 20 V58 H6 Z')),(A,p('M34 20 A12 6 0 0 1 58 20 V58 H34 Z')),(C,r(6,28,24,3)),(C,r(34,28,24,3)),(C,p('M18 35 Q24 43 24 46 A6 6 0 0 1 12 46 Q12 43 18 35 Z')),(C,p('M46 35 Q52 43 52 46 A6 6 0 0 1 40 46 Q40 43 46 35 Z'))]
B['gas_terminal']=[(A,c(32,30,22)),(C,line('M8 30 H56',3)),(A,line('M18 44 L13 60 M46 44 L51 60 M32 48 V60',5)),(A,r(8,57,48,4)),(C,p('M32 15 Q38 21 32 26 Q26 21 32 15 Z'))]
B['lab']=[(A,p('M22 4 H42 V9 H39 V24 L56 53 Q58 60 51 60 H13 Q6 60 8 53 L25 24 V9 H22 Z')),(C,p('M30 9 H34 V26 L41 38 H23 L30 26 Z')),(C,c(27,48,3)),(C,c(38,51,3.4))]
B['building']=[(A,p('M14 6 H40 V58 H14 Z')),(A,r(43,24,12,34)),(A,r(6,56,52,4))]+[(C,r(x,y,6,6)) for x in (19,29) for y in (13,24,35,46)]+[(C,r(46.5,y,5,5)) for y in (30,40)]
B['airbase']=[(A,c(32,32,29)),(C,r(17,9,3,46)),(C,r(44,9,3,46)),(C,p('M32 10 L35 20 L43 29 V33 L35 30 V37 L39 41 V44 H25 V41 L29 37 V30 L21 33 V29 L29 20 Z'))]+[(C,r(x,48,3,7)) for x in (24,30.5,37)]
B['hangar']=[(A,p('M4 58 V34 Q4 10 32 10 Q60 10 60 34 V58 Z')),(C,p('M13 58 V38 Q13 22 32 22 Q51 22 51 38 V58 Z')),(A,p('M32 28 L35 37 L47 45 V49 L35 46 V54 H29 V46 L17 49 V45 L29 37 Z'))]
B['bunker']=[(A,p('M4 56 L14 26 H50 L60 56 Z')),(C,r(18,35,28,6))]
B['depot']=[(A,p('M4 24 L32 8 L60 24 V58 H4 Z')),(C,r(13,31,38,27)),(A,r(17,45,13,13)),(A,r(34,45,13,13)),(A,r(25.5,31,13,11))]
B['ammo_bunker']=[(A,p('M4 58 Q6 20 32 20 Q58 20 60 58 Z'))]+[(C,p(f'M{x} 31 Q{x+4} 36 {x+4} 41 V53 H{x-4} V41 Q{x-4} 36 {x} 31 Z')) for x in (20,32,44)]
B['radar_station']=[(A,poly(24,58,40,58,36,34,28,34)),(A,p('M10 8 Q8 36 38 42 Z')),(A,line('M22 26 L36 13',4)),(A,c(38,11,5)),(A,r(16,56,32,4))]
B['power_plant']=[(A,p('M8 58 Q16 36 11 14 H33 Q28 36 36 58 Z')),(A,p('M40 58 Q43 44 40 28 H56 Q53 44 58 58 Z')),(C,poly(24,20,15,38,21,38,18,52,29,33,23,33))]
B['command_post']=[(A,p('M6 58 V30 H58 V58 Z')),(A,line('M32 30 V4',4)),(A,p('M34 4 L52 10 L34 17 Z')),(C,r(13,38,10,8)),(C,r(41,38,10,8)),(C,r(27,42,10,16))]
B['tower']=[(A,p('M12 8 H52 L46 26 H18 Z')),(A,poly(24,30,40,30,43,60,21,60)),(C,poly(17.5,13,30,13,30,21,20,21)),(C,poly(34,13,46.5,13,44,21,34,21))]
def svg(ops,size=64,color='#fff',ident='m'):
    m=''.join(s if k=='raw' else (f'<g fill="#fff" color="#fff">{s}</g>' if k=='+' else f'<g fill="#000" color="#000">{s}</g>') for k,s in ops)
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="{size}" height="{size}"><mask id="{ident}" maskUnits="userSpaceOnUse" x="0" y="0" width="64" height="64">{m}</mask><rect width="64" height="64" fill="{color}" mask="url(#{ident})"/></svg>'
