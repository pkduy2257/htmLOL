# Cắt lại toàn bộ hiệu ứng chiêu từ video kỹ năng với thông số đã chọn tay (thời điểm đỉnh, sắc độ, bám theo), cỡ SCALE (mặc định 0,72: tướng trong
# video cao khoảng 88 điểm ảnh, tướng trong trận 64).
# Cách chạy: bash cut_all.sh [SCALE]
SCALE=${1:-0.72}
V="D:/game model/abilityvid"; O="D:/game model/abilityvid/out"
cd "$(dirname "$0")"
export PYTHONIOENCODING=utf-8
run() { python auto_cut.py "$V/$1.mp4" "$2" "$O" --scale "$SCALE" "${@:3}" 2>&1 | tail -1; }
run yasuo_Q yasuo_q3_tornado --hue 110,150 --track 300,300 --peak 6.8 --before 0.6 --after 0.6
run yasuo_W yasuo_w_windwall --hue 70,150 --peak 2.0 --before 0.9 --after 0.3
run yasuo_E yasuo_e_dash --peak 0.85 --before 0.25 --after 0.5 --track 260,180
run yasuo_R yasuo_r --hue 95,155 --peak 3.2 --before 0.5 --after 0.7 --track 300,300
run zed_Q zed_q_shuriken --hue 0,20 --peak 1.05 --before 0.2 --after 0.4 --track 220,160
run zed_W zed_w_shadow --peak 1.2 --before 0.2 --after 0.6 --track 190,190
run zed_E zed_e_slash --peak 0.8 --before 0.3 --after 0.6
run zed_R zed_r --hue 0,22 --peak 1.4 --before 0.6 --after 0.6 --track 240,240
run leesin_Q leesin_q_missile --hue 95,150 --peak 0.64 --before 0.16 --after 0.16 --track 170,170
run leesin_Q leesin_q_wave --hue 95,150 --peak 1.05 --before 0.2 --after 0.4 --track 220,220
run leesin_W leesin_w_shield --hue 95,150 --peak 1.0 --before 0.5 --after 0.7 --track 220,220
run leesin_E leesin_e_tempest --hue 5,35 --peak 2.1 --before 0.4 --after 0.6 --track 220,220
run leesin_R leesin_r_kick --peak 0.8 --before 0.4 --after 0.8
