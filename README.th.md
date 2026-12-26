# windows-soft-desktop

[English](README.md)

ทำให้หน้าต่างบน Windows 11 มุมมนอยู่เสมอ พร้อมไฟล์ตั้งค่าหน้าจอชุดที่ใช้คู่กัน

ปกติ Windows 11 จะเปลี่ยนมุมหน้าต่างเป็นเหลี่ยมเมื่อขยายเต็มจอหรือแบ่งจอ **soft-maximize** เป็นโปรแกรมเล็กๆ ที่รันเบื้องหลัง คอยวางหน้าต่างไว้ที่เดิมแต่เว้นขอบ 6 px มุมจึงยังมน และทำให้หน้าต่างที่ไม่ได้ใช้อยู่จางลงด้วย ส่วน **desktop-fx** เป็นเอฟเฟกต์เล็กๆ เช่น หิมะ ที่ตกอยู่หลังหน้าต่างที่กำลังใช้

[![ตัวอย่างหน้าจอ: มุมมน หน้าต่างที่จางลง และเอฟเฟกต์](media/showcase.webp)](media/showcase.mp4)

[ดูแบบ 1080p](media/showcase.mp4) (29 วินาที ไม่มีเสียง)

> **รุ่นทดลอง** ทดสอบบน Windows 11 เครื่องเดียว และส่วนใหญ่ใช้หน้าต่างทดสอบ ยังไม่ได้ลองวิดีโอเต็มจอ เกม หลายจอ และแอปทั่วไปอีกหลายตัว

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
| `soft-maximize.exe guard` | เฝ้าหน้าต่าง และเปิดกลับเองในราว 1 วินาทีถ้าแครช ใช้ตอนเข้า Windows เติม `nodim` ได้ถ้าไม่ต้องการให้จาง |
| `soft-maximize.exe toggle` | สลับขนาดหน้าต่างปัจจุบันหนึ่งครั้ง |
| `soft-maximize.exe undim` | คืนหน้าต่างที่จางให้ทึบ |
| `soft-maximize.exe off` | ปิดโปรแกรม และคืนหน้าต่างที่จางให้ทึบ |

ปรับระยะขอบหรือความจางได้ที่ `GAP` กับ `DIM` ใน `soft-maximize.cs` แล้วติดตั้งใหม่

### ข้อจำกัดที่ทราบ

- โปรแกรมปกติแก้หน้าต่างที่รันแบบ administrator ไม่ได้ จึงปล่อยไว้ตามเดิม
- ข้ามหน้าต่างที่ปรับขนาดไม่ได้ เช่น เกมหลายเกม
- หน้าต่างที่แบ่งจอแล้วจะไม่ปรับขนาดตามหน้าต่างข้างๆ เพราะออกจากสถานะ Snap แล้ว

## desktop-fx

เอฟเฟกต์เล็กๆ 6 แบบ: `snow` หิมะ, `sakura` ซากุระ, `rain` ฝน, `firefly` หิ่งห้อย, `lantern` โคมลอย และ `star` ดาวที่มีดาวตกเป็นพักๆ

- ตกอยู่หลังหน้าต่างที่โฟกัส แต่อยู่หน้าหน้าต่างอื่น และคลิกทะลุได้
- หยุดวาดเมื่อหน้าต่างที่โฟกัสบังเกือบทั้งจอ ช่วงที่วาดอยู่ใช้ราว 1% ของ Ryzen 5 5600H ส่วน RAM ดูที่ [RAM ที่ใช้](#ram-ที่ใช้) ยังไม่ได้วัดภาระการ์ดจอ
- ซ่อนเองเมื่อมีหน้าต่างเต็มจอ ส่วนการซ่อนตอนล็อกจอและลดเฟรมครึ่งหนึ่งตอนใช้แบตเตอรี่เขียนไว้แล้วแต่ยังไม่ได้ทดสอบ
- ติดไปในภาพแคปหน้าจอและตอนแชร์จอด้วย

### ติดตั้ง

```powershell
powershell -ExecutionPolicy Bypass -File .\desktop-fx\install.ps1 -Effect snow
```

สคริปต์จะสร้างโปรแกรมไว้ที่ `%LOCALAPPDATA%\desktop-fx` และเพิ่มงานชื่อ `DesktopFx` ใน Task Scheduler ให้เริ่มเอฟเฟกต์ล่าสุดตอนเข้า Windows ถ้าไม่ต้องการให้เติม `-NoLogon` ส่วนการถอนให้รัน `desktop-fx\uninstall.ps1` แบบเดียวกัน

### วิธีใช้

เพิ่มบรรทัดนี้ใน PowerShell profile เพื่อให้สั่งสั้นๆ ได้:

```powershell
function fx { & "$env:LOCALAPPDATA\desktop-fx\desktop-fx.exe" @args }
```

| คำสั่ง | ผล |
|---|---|
| `fx sakura` | เริ่มเอฟเฟกต์ แทนตัวที่เปิดอยู่ |
| `fx snow amount=2 speed=0.5 size=1.5 opacity=0.6` | เหมือนกันแต่ปรับค่าได้ ปกติคือ 1 |
| `fx last` | เริ่มเอฟเฟกต์ล่าสุดอีกครั้ง |
| `fx off` | ค่อยๆ จางแล้วปิด |

## ไฟล์ตั้งค่าหน้าจอ

สำรองไฟล์เดิมของคุณก่อนคัดลอกไปทับ

| ไฟล์ | คัดลอกไปที่ | ใช้กับ |
|---|---|---|
| `config/yasb/*` | `%USERPROFILE%\.config\yasb\` | [YASB](https://github.com/amnweb/yasb) 2.1.0 |
| `config/komorebi/komorebi.json` | `%USERPROFILE%\` | [komorebi](https://github.com/LGUG2Z/komorebi) 0.1.41 (ไม่บังคับ) |
| `config/komorebi/whkdrc` | `%USERPROFILE%\.config\` | [whkd](https://github.com/LGUG2Z/whkd) 0.2.10 (ไม่บังคับ) |
| `config/flow-launcher/Mocha Desktop.xaml` | `%APPDATA%\FlowLauncher\Themes\` | [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) 2.1.4 |

หลังคัดลอก:

1. ติดตั้งฟอนต์ JetBrainsMono Nerd Font เพราะแถบด้านบนและธีม Flow ใช้ `JetBrainsMono NFP`
2. เฉพาะคนที่ใช้ komorebi: รัน `komorebic fetch-asc` เพื่อโหลด `applications.json` ที่ `komorebi.json` อ้างถึง
3. ถ้าจะใช้ช่องอากาศ ขอ key ฟรีจาก [weatherapi.com](https://www.weatherapi.com/) เก็บในตัวแปรระบบ `YASB_WEATHER_API_KEY` แล้วแก้ `location` ใน `config.yaml`
4. แก้โฟลเดอร์วอลเปเปอร์ ชื่อไดรฟ์ และปุ่ม Zen Browser ใน `config.yaml` ให้ตรงกับเครื่องคุณ

**komorebi เป็นตัวเลือกเสริม** และหน้าจอชุดนี้เลิกใช้แล้ว มุมมน การเว้นขอบ หน้าต่างจาง และเอฟเฟกต์ไม่ต้องใช้ komorebi ถ้าลงเพิ่ม ไฟล์ชุดนี้ตั้งให้หน้าต่างใหม่ทุกบานลอย จึงได้ขอบสี workspace และปุ่มลัด โดยไม่บังคับจัดหน้าต่าง ถ้าไม่ลง แถบด้านบนจะซ่อนปุ่ม workspace เอง

ใน `whkdrc` ปุ่ม `Alt+Shift+F` เรียก soft-maximize ซึ่งต้องติดตั้งก่อน ปุ่มอื่นเกือบทั้งหมดต้องใช้ komorebi ถ้าใช้แค่ whkd ให้ลบออก

หน้าจอชุดนี้ใช้ [Buttery Taskbar](https://github.com/CrypticButter/ButteryTaskbar) ค่าเริ่มต้นด้วย ผู้พัฒนาปิดโปรเจกต์ไปแล้ว

### RAM ที่ใช้

| โปรแกรม | อยู่ใน RAM | จองไว้ |
|---|---:|---:|
| Flow Launcher | 70 MB | 162 MB |
| YASB | 27 MB | 108 MB |
| desktop-fx | 15 MB | 35 MB |
| Buttery Taskbar | 6 MB | 34 MB |
| soft-maximize | 3 MB | 45 MB |
| whkd | ไม่ถึง 1 MB | 2 MB |
| **รวม** | **122 MB** | **386 MB** |

- วัดครั้งเดียวเมื่อ 2026-12-26 บนเครื่อง RAM 16 GB หลังเปิดโปรแกรมไว้หลายชั่วโมง เป็นค่าเฉลี่ยจากการอ่าน 10 ครั้งในราว 20 วินาที
- "อยู่ใน RAM" คือ private working set ของแต่ละโปรแกรม Windows จะลดค่านี้เมื่อโปรแกรมว่าง ช่วงเพิ่งเข้า Windows จึงอาจใช้มากกว่านี้ ส่วน "จองไว้" คือหน่วยความจำทั้งหมดที่โปรแกรมขอ รวมส่วนที่ Windows บีบอัดหรือย้ายลงดิสก์แล้ว
- komorebi เป็นตัวเลือกเสริมและไม่ได้เปิดตอนวัด จึงไม่อยู่ในตารางและยอดรวม ส่วน soft-maximize นับรวมสองโปรเซส (`guard` กับตัวเฝ้าหน้าต่าง) และ desktop-fx เปิดแบบ `rain`

## License

`soft-maximize` กับ `desktop-fx` เป็น MIT ส่วนไฟล์ตั้งค่าต่อยอดจากโปรเจกต์อื่น และไฟล์ของ komorebi ไม่ใช่ MIT ดู [THIRD-PARTY.md](THIRD-PARTY.md)
