"""Append the 84 by 92 metre western burial garden to the original station bake."""
import itertools
import re


def extend(grid):
    report = grid['report']
    assert len(grid['walk']) == 474 and len(grid['heights'][0]) == 174
    from pathlib import Path
    import csv,math
    source=Path(__file__).resolve().parents[3] / 'Assets/PrivateArt/Aschenwacht_II_Game/Grabhain/Grabgruppen.csv'
    beds=[]
    for _,x,z,w,h,d,yaw in csv.reader(source.open()):
        angle=math.radians(float(yaw))
        half_x=(abs(math.cos(angle))*float(w)+abs(math.sin(angle))*float(d))/2+.42
        half_z=(abs(math.sin(angle))*float(w)+abs(math.cos(angle))*float(d))/2+.42
        beds.append((float(x),float(z),half_x,half_z))
    rows = []
    for row, encoded in enumerate(grid['walk']):
        original = ''.join(int(n) * c for n, c in re.findall(r'(\d+)([.#])', encoded))
        z = -47.5 + (row + .5) * .25
        cells = list('#' * 336 + original)
        nearby=[(gx,hx) for gx,gz,hx,hz in beds if abs(z-gz)<hz]
        for col in range(354):
            x = -127.5 + (col + .5) * .25
            garden = -125 < x < -42.6 and -45 < z < 45
            gate = -44 < x < -39 and abs(z-3) < 2.15
            if garden:
                # The two burial beds flank a north–south processional aisle.
                grave = any(abs(x-gx)<1.62 for gx in (-114,-104,-64,-54)) and any(abs(z-gz)<2 for gz in (-33,-22,-11,15,26,37))
                shrine = abs(x+84)<5 and abs(z-32)<4.4
                tree = any(abs(x-t)<2 for t in (-120,-48)) and any(abs(z-t)<2 for t in (-38,-18,20,39))
                garden = not (grave or shrine or tree or any(abs(x-gx)<hx for gx,hx in nearby))
            if garden or gate: cells[col]='.'
        rows.append(''.join(str(len(list(g)))+k for k,g in itertools.groupby(cells)))
    grid['walk'] = rows
    grid['heights'] = ['4'*168 + line for line in grid['heights']]
    return grid
