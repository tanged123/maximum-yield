cd ~/a/run; G=$PWD/game
(timeout 110 mono run.exe $G $PWD/lib $PWD/A > base.txt 2>&1 &) ; timeout 115 mono run.exe $G $PWD/lib $PWD/A $PWD/B > all.txt 2>&1; sleep 1
for f in base all; do echo "== $f"; grep -c ^OK $f.txt; grep -A3 -E "^(FAIL|LOADF|TYPEL|DUP)" $f.txt | cut -c1-210 | head -${1:-50}; done
