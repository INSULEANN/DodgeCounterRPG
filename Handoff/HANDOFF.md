# Handoff: RUNE / Dodge & Counter (Windows -> Mac, 2026-12-22)

ผู้ใช้เขียนภาษาไทย ให้ตอบภาษาไทย อ่านไฟล์นี้และ `README.md` (หัวข้อ 0) ก่อนเริ่ม

## โปรเจคคืออะไร
เกมมือถือแนวตั้ง (Unity 6000.6.10f1) สำหรับวิทยานิพนธ์: RPG + Gamification กระตุ้นให้คนอายุ 19-24 แถวสวนเบญจกิติออกกำลังกาย
ทดลอง 4 สัปดาห์ 30 คน แบบ One-Group Pretest-Posttest ฉากต่อสู้ (หลบ/ปัด/สวน + เทิร์นเบส) เล่นได้แล้ว

## งานที่ผู้ใช้สั่งล่าสุด (ยังไม่ได้เริ่มเขียนโค้ด)
**ทำหน้า "สร้างตัวละคร" + "Camp" (Home)** ตาม `Handoff/mockups/` และ user flow ด้านล่าง
1. เอาภาพใน `Handoff/art/` เข้า `Assets/` (ลบพื้นหลังสีชมพูก่อน, filter = Point)
2. ชุด UI สไตล์พิกเซล (ต่อจาก `Scripts/UI/UIKit.cs`, UI ทั้งหมดสร้างด้วยโค้ด)
3. หน้าตั้งชื่อ + เลือก Class (แสดง Stats/Skill ที่ต่างกัน) เฉพาะครั้งแรก แล้วเข้า Camp
4. หน้า Camp ตาม mockup; ปุ่ม COMBAT ต้องเช็ก `Character.CombatUnlocked` (มีกติกาแล้ว ยังไม่มีอะไรบังคับ)
5. จบไฟต์แล้วกลับ Camp ได้ จากนั้นรันเทสต์และดูภาพจริง

UI ให้อ่านผ่าน `GameProgress` ตัวเดียว; คอมเมนต์ใน `Scripts/Meta/Runtime/MetaGameController.cs` บอกว่าหน้าไหนใช้ API อะไร
ระบบ RPG ปิดอยู่: เปิดที่ GameBootstrap > Enable Meta

## ภาพที่มี
camp (พื้นหลัง), road (การ์ด Next Move), knight, ranger, monk, icon_coin, icon_flame
ยังขาดไอคอน: รองเท้า, นาฬิกา, อาหาร/แคลอรี, ดาบไขว้, ม้วนเควสต์, มงกุฎ, ร้านค้า, หมวก, เป้, สมุด, avatar, เฟือง, แม่กุญแจ
(ของเดิมวาดด้วย ComfyUI/FLUX บนเครื่อง Windows ซึ่ง Mac ไม่มี)

## User flow "RUNE" (Canva: https://canva.link/lcd02rmabnmnu92)
- หลัก: เปิดแอป > Login (Email/Google/Apple), Sign Up, Forgot/Reset Password > ครั้งแรก: ตั้ง Username > Create Character เลือก Class > Home
- Home ไปได้: Map, Leaderboard, Quest, Shop, Start! (วิ่ง), Character, Profile
- วิ่ง: กดเริ่ม > วิ่ง > STOP > พอหรือยัง (วิ่งต่อ/เสร็จ)
- Map: เลือกด่าน > ล็อก: กลับไปวิ่งทำภารกิจปลดล็อก / ปลดแล้ว: ด่านเนื้อเรื่องหรือด่านต่อสู้ > ผ่าน: รับรางวัล / ไม่ผ่าน: Try again หรือกลับไปวิ่งให้แข็งแกร่งขึ้น
- Quest: รายวัน/สัปดาห์/ซีซัน > รับรางวัล หรือทำต่อ (ไปหน้าวิ่งหรือด่าน)
- Character: แท็บ Character (Skill/Stats), Gear, Static (สถิติวิ่ง)
- Store: หมวดสินค้า > รายละเอียด > มีแล้ว: สวมใส่ / ซื้อ > เงินไม่พอ: ไป Home หรือ Quest
- Leaderboard: วิ่งไกลสุด / วิ่งต่อเนื่องนานสุด; Daily, Weekly, Season, All-time, สถิติตัวเอง; กดรับรางวัล; ดูโปรไฟล์คนอื่น
- Profile: Username, ฉายา, แบนเนอร์, UID, สถิติ, ตัวละคร

### จุดที่ flow ไม่ตรงกับโค้ด/สเปกเดิม (ถามผู้ใช้เมื่อถึงงานนั้น)
- Season: flow = 3 เดือน, โค้ดตั้งไว้ 28 วัน (ตามการทดลอง 4 สัปดาห์)
- Leaderboard: flow = ระยะทาง/วิ่งต่อเนื่อง และมี Weekly, mockup = จำนวนก้าว ไม่มี Weekly
- ยังไม่มีในโค้ด: Login, Map/ด่าน, Profile (ฉายา/แบนเนอร์), การจับเวลาวิ่งต่อเนื่อง
- ชื่อ Class (knight/ranger/monk), เลเวลปลดล็อก 3, เป้า 3000 ก้าว, รางวัล, เนื้อเรื่อง เป็นค่าสมมติ

## สถานะการทดสอบ (บน Windows)
EditMode 35/35, PlayMode 2/2, LogicTests 60/60 ผ่าน ยังไม่เคยรันบน Mac หรือมือถือ ยังไม่มีคนฟังเสียง/ลองจังหวะจริง
เทสต์ PlayMode เรียก `PlayerPrefs.DeleteAll()` ทำให้ค่าตั้งของเกมถูกรีเซ็ต
`Tools/LogicTests/run-tests.ps1` เป็นของ Windows บน Mac ใช้ (ปิด Unity ก่อน):

    /Applications/Unity/Hub/Editor/6000.6.10f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults /tmp/edit.xml -logFile /tmp/edit.log

## ข้อจำกัดของโค้ด
- `Scripts/Core` ต้องเป็น C# 5 ล้วน; `Scripts/Meta/Core` ห้ามใช้ UnityEngine
- เนื้อหาเกมอยู่ใน ScriptableObject ที่ `Assets/Game/Data`; เพิ่มค่าใหม่ใน `DefaultContent.cs` ต้องผ่าน `Editor/DataMigration.cs`
- ไม่มี git: สำรองหรือ `git init` ก่อนแก้เยอะ
- นับก้าว/GPS ทำงานเฉพาะตอนเปิดแอป; แคลอรีเป็นค่าประมาณ ห้ามใช้วัดผลวิจัย
