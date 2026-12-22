# อาชีพและ stats

**โค้ด:** `Scripts/Meta/Core/CharacterSystem.cs`, `GearEffects.cs`, `DefaultMetaDefinitions.cs` | **หน้าจอ:** Hero > Build

## อาชีพ
| อาชีพ | Strength | Vitality | Agility | Focus | สกิล (เลเวลที่ปลดล็อก) |
|---|---|---|---|---|---|
| Knight | 6 | 7 | 4 | 5 | Heavy Strike (1), Breaker (3), Counter Blow (5), Crippling Blow (8) |
| Ranger | 5 | 6 | 7 | 4 | Quick Combo (1), Rending Slash (3), Counter Blow (5), Crippling Blow (8) |
| Monk | 5 | 6 | 5 | 6 | Counter Blow (1), Quick Combo (3), Crippling Blow (5), Breaker (8) |

ทุกอาชีพมีแต้มเริ่มต้นรวม 22 เท่ากัน

## Stats ต่อ 1 แต้ม
| Stat | ผล |
|---|---|
| Strength | ดาเมจ +2.5% |
| Vitality | HP +2 |
| Agility | โบนัสสวนกลับ +4%, ช่วงเวลาหลบ +0.5% (รวมแล้วไม่เกิน 20%) |
| Focus | ดาเมจสกิล +1.5%, พลังงานจากการหลบและโจมตี +2% |

- ได้ 3 แต้มต่อเลเวล เลเวลสูงสุด 100
- EXP ไปเลเวลถัดไป = 100 + 50 x (เลเวลปัจจุบัน - 1)
- ปลดล็อกการต่อสู้ที่เลเวล 3

## สิ่งที่ทำเพิ่ม
- หน้าอัปแต้มและเลือกสกิล พร้อมจุดแดงเตือนเมื่อมีแต้มเหลือ
- Agility และ Focus มีผลจริงในไฟต์ เดิม Focus เพิ่มแค่พลังงานสูงสุดซึ่งแทบไม่มีผล
- พลังงานโบนัสจากรางวัล (Max Stamina) เพิ่มทั้งค่าสูงสุดและค่าเริ่มไฟต์
- ปรับแต้มเริ่มต้นของ Knight และ Ranger ให้อาชีพใกล้เคียงกันขึ้น

## ข้อควรรู้
- Combat Power เป็นตัวเลขแสดงผลเท่านั้น รางวัลชนิด Power จึงเพิ่มเลขนี้แต่ไม่ทำให้สู้แรงขึ้น
