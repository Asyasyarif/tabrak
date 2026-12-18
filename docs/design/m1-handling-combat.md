# M1.06 — Tuning awal untuk playtest

Komposisi §1.4 adalah panduan desain. Angka di bawah merupakan konfigurasi awal, bukan hasil pengukuran.

- 60% fondasi berkendara. Pertahankan suspensi empat titik, momentum saat terbang dan traksi yang kembali bertahap. Di Raycast, rem minimal 50% sambil belok minimal 55% pada kecepatan maju 8 m/s dan minimal dua roda menyentuh permukaan memulai drift. Grip lateral belakang turun ke 46% dalam 0,12 detik dan kembali dalam 0,36 detik. Rem biasa tetap bekerja di depan.
- 25% combat. Pertahankan interval MG 0,083 detik, sebaran 0,8°, pitch turun 1,5° dan jangkauan 35 m. Tembakan mengikuti laras. Kamera menerima sentakan terpisah sehingga recoil dan landing tidak mengubah arah raycast. Uji tembakan otomatis sambil drift dan setelah mendarat. Pastikan kamera kembali stabil tanpa menggeser kemudi.
- 15% identitas mobile. Stick dua sumbu dan tombol rem yang sama dipakai untuk drift. Recover muncul setelah 1,5 detik terbalik atau gas tertahan saat hampir diam. Area spawn harus bebas dengan empat tumpuan statis. Kamera membatasi gabungan efek ke 3 cm dan 0,25°. Gerakan tembakan hanya ke belakang.

## Kamera nyaman

- Di bawah Reset Cam, ketuk Shake untuk beralih Low → Off → High → Medium → Low. Low adalah pilihan awal. Off menghilangkan semua efek kamera tambahan dari tembakan, pendaratan dan ledakan. Kamera tetap mengikuti mobil dan merespons sentuhan. Pilihan tersimpan di perangkat.
- Pada Low, MG mundur 1,5 mm dan bertahan 105 ms sejak peluru terakhir, lalu kembali selama 40 ms. Rentetan 12 peluru/detik mempertahankan posisi. Roket mundur 6 mm dan kembali dalam 100 ms. Tidak ada rotasi akibat tembakan.
- Ledakan memakai sinyal terkuat dengan atenuasi jarak, frekuensi 12 Hz, tanpa roll. Pendaratan ringan tidak menimbulkan efek kamera. Pendaratan berat menurunkan kamera hingga 6 mm selama maksimal 120 ms di Low.
- Haptic terpisah, default Off. Jika aktif, satu pulsa di awal rentetan, saat peluncuran roket atau pendaratan keras, dengan jeda minimal 250 ms. Implementasi awal ini belum mencakup seluruh prioritas dan pengaturan intensitas M2.05.
- Uji Low dan Off sambil menahan fire, berpindah arena dan kembali dari pause. Periksa tombol pada layar kecil, horizon, posisi bidikan, dan pengaturan setelah aplikasi dibuka ulang.

## Parameter profil

| Profil | Massa kg | Batas maju km/j | Sudut setir ° | Grip |
|---|---:|---:|---:|---:|
| Coupe | 1200 | 100 | 32 | 1,8 |
| Roadster | 940 | 115 | 37 | 1,8 |
| Utility | 1750 | 86 | 26 | 1,8 |
| Rally | 1280 | 108 | 32 | 1,95 |

Coupe terpasang di VehicleSpike_Raycast. Untuk mobil lain gunakan salinan preset melalui importer. Saat Play Mode, menu konteks RaycastVehicle → Save runtime tuning to assigned profile menyimpan nilai runtime ke profil terkait. Kurva dan inertiaScale diatur langsung di aset. Mulai ulang Play Mode agar perubahan massa dan inersia diterapkan.

## Hasil pengukuran yang masih diperlukan

| Profil | 0–60 km/j | Puncak | Radius 15/25 m/s | Jarak rem | Landing | Playtest |
|---|---|---|---|---|---|---|
| Coupe | — | — | — | — | — | — |
| Roadster | — | — | — | — | — | — |
| Utility | — | — | — | — | — | — |
| Rally | — | — | — | — | — | — |

Tanda kosong berarti belum diukur. Untuk Utility, 25 m/s melebihi batas konfigurasi. Catat kecepatan aktual saat menguji radius. Jalankan Presets_DriveBrakeSteerDriftAndLand untuk log akselerasi dan jarak pengereman awal. Lengkapi pengujian ramp lurus dan menyudut, tepi ramp, satu sisi, lereng serta benturan pada tiap model. Rekam input tiga jari, frame time, GC dan kamera pada Android dan iPhone. M1.06 tetap menunggu M2.02 dan persetujuan owner.

## Kontrol dan telemetri kendaraan

Kedua scene memakai sudut Ackermann dari posisi dudukan roda. Roda bagian dalam berbelok lebih tajam. Batas kemudi mempertimbangkan kecepatan, lebar jejak roda dan tinggi pusat massa. Hambatan udara sebanding dengan kuadrat kecepatan. WheelCollider tetap memakai radius fisika 0,45 m dan koreksi posisi mesh dari uji sebelumnya. Pegas dan peredam mengikuti beban rata-rata per roda. Titik penerapan gaya berada sekitar 0,15 m di bawah perkiraan pusat massa.

Raycast memakai empat titik kontak dan jari-jari 0,3477 m. Setiap langkah fisika membaca posisi Rigidbody, mengabaikan collider sendiri dan memilih hit terdekat dari maksimal delapan hasil per roda. Kecepatan di titik kontak dihitung relatif terhadap permukaan. Platform dinamis menerima gaya reaksi pegas, ban dan anti-roll. Untuk mencapai kecepatan yang sama, gaya penghenti mempertimbangkan massa kedua benda. Roda visual tetap mengikuti poros suspensinya.

### Cara mencoba di Raycast

- Tekan Brake saja untuk mengerem dengan roda depan. Tahan sampai berhenti untuk mundur.
- Tekan gas dan rem bersamaan ketika mobil melaju untuk mengunci roda belakang. Lepas salah satu pedal untuk mengakhiri rem tangan. Gas otomatis tidak memicu kombinasi ini.
- Mulai kombinasi yang sama saat kecepatan memanjang di bawah 1 m/s untuk burnout. Belok untuk mengurangi pengereman roda depan sisi dalam. Mode ditentukan ketika kombinasi dimulai, sehingga mobil yang melambat dengan rem tangan tidak beralih sendiri ke burnout.
- Untuk drift, rem sambil belok, lalu tekan gas dan arahkan kemudi berlawanan dengan putaran mobil. Lepas gas untuk memulihkan grip belakang secara bertahap.

### Panel Tune di Editor dan development build

Halaman Aids mengatur ABS, kontrol traksi, bantuan kemudi dan bantuan drift. Halaman Drive mengatur pembagian torsi ke belakang, kekuatan diferensial, tambahan bias belakang saat drift dan pilihan Open, Brake atau LSD. Reset mengembalikan setelan awal. Perubahan slider berlaku selama sesi tanpa menulis ke aset profil.

Wheels menampilkan tingkat transmisi serta panjang suspensi (mm), slip memanjang (%), torsi kontak (Nm) dan sudut kemudi (derajat) untuk FL, FR, RL, RR. Slip memakai penyebut minimal 1 m/s agar stabil di dekat nol. Torsi kontak dihitung dari gaya memanjang setelah pembatasan traksi dikalikan radius ban.

Transmisi otomatis memakai tiga tingkat berdasarkan kecepatan relatif terhadap jalan. Saat seluruh roda terangkat, tingkat gigi dan kecepatan putar roda dipertahankan. Jika hanya satu roda terangkat, roda tersebut bisa berputar bebas di bawah tenaga mesin. Model diferensial memperkirakan pembagian gaya dari selisih kecepatan dan slip. Profil menyediakan kurva mesin, kemudi dan respons ban. Pergantian fisik gandar atau jumlah roda selama permainan belum didukung pada Raycast.

Rujukan Unity untuk [gaya pada titik kontak](https://docs.unity3d.com/6000.7/Documentation/ScriptReference/Rigidbody.AddForceAtPosition.html), [kecepatan titik](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Rigidbody.GetPointVelocity.html) dan [titik penerapan gaya WheelCollider](https://docs.unity3d.com/6000.7/Documentation/ScriptReference/WheelCollider-forceAppPointDistance.html).
