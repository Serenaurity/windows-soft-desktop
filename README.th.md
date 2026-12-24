# windows-soft-desktop

[English](README.md)

ทำให้หน้าต่างบน Windows 11 มุมมนอยู่เสมอ พร้อมไฟล์ตั้งค่าหน้าจอชุดที่ใช้คู่กัน

ปกติ Windows 11 จะเปลี่ยนมุมหน้าต่างเป็นเหลี่ยมเมื่อขยายเต็มจอหรือแบ่งจอ **soft-maximize** เป็นโปรแกรมเล็กๆ ที่รันเบื้องหลัง คอยวางหน้าต่างไว้ที่เดิมแต่เว้นขอบ 6 px มุมจึงยังมน และทำให้หน้าต่างที่ไม่ได้ใช้อยู่จางลงด้วย

> **รุ่นทดลอง** ทดสอบบน Windows 11 เครื่องเดียว และส่วนใหญ่ใช้หน้าต่างทดสอบ ยังไม่ได้ลองวิดีโอเต็มจอและแอปทั่วไปอีกหลายตัว

## soft-maximize

- กดขยายหน้าต่างตามปกติ จะได้เกือบเต็มจอแบบเว้นขอบ กดซ้ำเพื่อกลับขนาดเดิม
- แบ่งจอซ้ายขวาแล้วหน้าต่างอยู่ที่เดิม มีขอบเว้นและมุมมน
- หน้าต่างที่ไม่ได้โฟกัสจางลงเล็กน้อย ปิดได้
- เป็นโค้ด C# ไฟล์เดียว ใช้ตัวคอมไพล์ที่มากับ Windows ไม่ต้องลง SDK ไม่ใช้สิทธิ์ admin และไม่ต่อเน็ต

### ติดตั้ง

ดาวน์โหลดหรือ clone แล้วอ่านสคริปต์ก่อน จากนั้นรันในโฟลเดอร์นี้:

```powershell
powershell -ExecutionPolicy Bypass -File .\soft-maximize\install.ps1
```

สคริปต์จะสร้างโปรแกรมไว้ที่ `%LOCALAPPDATA%\SoftMaximize` และเพิ่มงานชื่อ `SoftMaximize` ใน Task Scheduler ให้เปิดเองตอนเข้า Windows ถ้าไม่ต้องการให้หน้าต่างจาง ให้เติม `-NoDim`

ถอนการติดตั้ง:

```powershell
powershell -ExecutionPolicy Bypass -File .\soft-maximize\uninstall.ps1
```

### คำสั่ง

| คำสั่ง | ผล |
|---|---|
| `soft-maximize.exe` | เฝ้าทุกหน้าต่างอยู่เบื้องหลัง |
| `soft-maximize.exe nodim` | เหมือนกัน แต่ไม่ทำให้จาง |
| `soft-maximize.exe toggle` | สลับขนาดหน้าต่างปัจจุบันหนึ่งครั้ง |
| `soft-maximize.exe undim` | คืนหน้าต่างที่จางให้ทึบ |

ปรับระยะขอบหรือความจางได้ที่ `GAP` กับ `DIM` ใน `soft-maximize.cs` แล้วติดตั้งใหม่

### ข้อจำกัดที่ทราบ

- โปรแกรมปกติแก้หน้าต่างที่รันแบบ administrator ไม่ได้ จึงปล่อยไว้ตามเดิม
- ข้ามหน้าต่างที่ปรับขนาดไม่ได้ เช่น เกมหลายเกม
- หน้าต่างที่แบ่งจอแล้วจะไม่ปรับขนาดตามหน้าต่างข้างๆ เพราะออกจากสถานะ Snap แล้ว

## ไฟล์ตั้งค่าหน้าจอ

สำรองไฟล์เดิมของคุณก่อนคัดลอกไปทับ

| ไฟล์ | คัดลอกไปที่ | ใช้กับ |
|---|---|---|
| `config/yasb/*` | `%USERPROFILE%\.config\yasb\` | [YASB](https://github.com/amnweb/yasb) 2.1.0 |
| `config/komorebi/komorebi.json` | `%USERPROFILE%\` | [komorebi](https://github.com/LGUG2Z/komorebi) 0.1.41 |
| `config/komorebi/whkdrc` | `%USERPROFILE%\.config\` | [whkd](https://github.com/LGUG2Z/whkd) 0.2.10 |
| `config/flow-launcher/Mocha Desktop.xaml` | `%APPDATA%\FlowLauncher\Themes\` | [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) 2.1.4 |

หลังคัดลอก:

1. ติดตั้งฟอนต์ JetBrainsMono Nerd Font เพราะแถบด้านบนและธีม Flow ใช้ `JetBrainsMono NFP`
2. รัน `komorebic fetch-asc` เพื่อโหลด `applications.json` ที่ `komorebi.json` อ้างถึง
3. ถ้าจะใช้ช่องอากาศ ขอ key ฟรีจาก [weatherapi.com](https://www.weatherapi.com/) เก็บในตัวแปรระบบ `YASB_WEATHER_API_KEY` แล้วแก้ `location` ใน `config.yaml`
4. แก้โฟลเดอร์วอลเปเปอร์ ชื่อไดรฟ์ และปุ่ม Zen Browser ใน `config.yaml` ให้ตรงกับเครื่องคุณ

komorebi ชุดนี้ให้หน้าต่างใหม่ทุกบานลอย จึงได้ขอบ workspace และปุ่มลัด โดยไม่บังคับจัดหน้าต่าง ส่วน `Alt+Shift+F` เรียก soft-maximize ซึ่งต้องติดตั้งก่อน

หน้าจอชุดนี้ใช้ [Buttery Taskbar](https://github.com/CrypticButter/ButteryTaskbar) ค่าเริ่มต้นด้วย ผู้พัฒนาปิดโปรเจกต์ไปแล้ว

## License

`soft-maximize` เป็น MIT ส่วนไฟล์ตั้งค่าต่อยอดจากโปรเจกต์อื่น และไฟล์ของ komorebi ไม่ใช่ MIT ดู [THIRD-PARTY.md](THIRD-PARTY.md)
