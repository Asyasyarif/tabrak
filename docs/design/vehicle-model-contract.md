# Impor kendaraan Raycast

Simpan sumber Blender di luar Assets. Catat sumber, izin penggunaan, dan perubahan di ThirdPartyNotices.md sebelum memasukkan model ke proyek. Gunakan satu folder per ID kendaraan. ID diawali huruf dan dapat memuat huruf, angka, serta garis bawah.

## Model Blender

- Gunakan meter, skala satu, rotasi nol, tanpa parent. Arah depan di Blender adalah −Y, atas +Z, kanan +X. Sidecar menyimpan koordinat Unity (x, z, −y).
- Mesh Body berorigin di tanah tepat antara kedua as roda. Tambahkan custom property numerik arch_height dalam meter dari tanah ke batas atas ruang roda. Titik terendah bounds bodi harus di atas tanah.
- Empat mesh Wheel_FL, Wheel_FR, Wheel_RL dan Wheel_RR berorigin di hub. Diameter pada sumbu Y dan Z harus sama dengan toleransi radius 5 mm. Titik bawah ban maksimal 1 cm dari tanah.
- Wajib ada Empty Socket_Weapon_MG, Socket_CameraTarget dan Socket_VFX_Exhaust. Socket tambahan memakai awalan Socket_. Versi pertama menyimpan posisi dengan rotasi identitas.
- Pakai material CarPaint, Chrome, DarkMetal, Rubber, Glass, RearLights atau Stripe. Maksimum 25.000 segitiga. Script mengabaikan kamera dan lampu, menerapkan Mirror dan membuang Subsurf di sesi sementara. Perbaiki sendiri skala, nama, jumlah segitiga, bentuk ban atau modifier lain yang gagal validasi. LOD dan Collider_* terpisah belum didukung.

## Ekspor dan validasi

Dari root proyek, ganti path sumber dan ID contoh sesuai model.

```sh
/Applications/Blender.app/Contents/MacOS/Blender -b /path/to/car.blend --python-exit-code 1 -P Tools/Blender/prepare_vehicle.py -- --out Assets/_Game/Art/Vehicles/V04 --preview
```

Di Unity pilih RoadCombat → Vehicle Import. Pilih V04.vehicle.json dan preset awal. Tombol Validate and build prefab membangun V04.prefab, V04.handling.asset dan V04.definition.asset. Saat impor ulang, profil per mobil tetap dipakai. Gunakan RoadCombat → Validate Vehicles atau metode RoadCombat.Editor.VehicleImport.ValidateAll untuk pemeriksaan aset. Jalankan impor ulang sesudah mengubah massa, kekakuan per atau panjang suspensi agar posisi mount sesuai sag statis.

Prefab memuat bodi, roda, Rigidbody, collider dari bounds, socket dan motor. Hubungkan driverSource ke TouchInputDriver saat menempatkannya di arena. Pasang kamera dan senjata lewat installer arena. Installer spike lama masih khusus Coupe. Jangan mengganti scene utama sebelum membandingkan orientasi, tingginya saat diam (±2 cm), collider dan posisi socket. Uji impor ulang dengan membandingkan GUID, material dan nilai tuning.
