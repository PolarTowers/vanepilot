# Cooler and fan presets: research and plan

Looked up 2026-12-31. Order: Newegg's "Best Selling" sort that day, sizes and colours of one model counted once. Built into the app 2026-12-31 as `CoolerModel` in `source\Setup.cs`.

**Only models with figures on the maker's own page or datasheet are in the app** (rule from 2026-12-31). The exact page is in `Source` for each entry in `Setup.cs`.

"Proposed minimum" is VanePilot's own choice from the maker's figures. No maker on this list was found to publish a recommended minimum percentage.

## Rules used
- Pump with a 3-pin plug, or with one published speed only: 100%, so the BIOS runs it.
- Pump with a published speed range: lowest / highest RPM, rounded up to the next 5%. If sources disagree, the stricter one.
- Fans: 30% (the motherboard limit) is enough, because they hold their lowest speed below that. Exception: fans that stop on purpose below a set percentage need a minimum above it, or the stopped-fan alarm goes off.

## AIOs (pump cable)
| # | Model | Published | Proposed minimum | Source |
|---|---|---|---|---|
| 1 | MSI MAG Coreliquid A13 | 3800 RPM, 3-pin | 100% | MSI datasheet, read |
| 2 | Gamdias Aura GL360 V2 | 3-pin, no pump speed given | 100% | gamdias.com, read |
| 3 | Antec Luna | 2600 RPM, 3-pin | 100% | antec.com, read |
| 4 | MSI MAG Coreliquid I360 | 3400 RPM, 4-pin | 100% | MSI datasheet, read |
| 5 | MSI MAG Coreliquid E360 | 3000 RPM, 4-pin | 100% | MSI datasheet, read |
| 6 | Cooler Master Elite Liquid | 3200 RPM, 4-pin | 100% | coolermaster.com, read |
| 7 | MSI MAG Coreliquid A15 | 3400 RPM, 4-pin | 100% | MSI datasheet, read |
| 8 | TRYX Panorama SE 360 | 2800-3600 RPM (some shops wrongly say 800-3600; the SE V2 has another pump) | 80% | tryx.com, read |
| 9 | Phanteks Glacier One M25 LCD | 3100 RPM at 100% duty | 100% | phanteks.com, read |
| 10 | Phanteks Glacier One S25-SE | 3100 RPM at 100% duty | 100% | phanteks.com, read |

Extra: be quiet! Silent Loop 3 (240, 360, 420), 1700-3500 RPM, 4-pin: 50%. bequiet.com, read. Corsair iCUE LINK Titan II runs from Corsair's own hub, so VanePilot can't control it.

These pumps have their own cable. Their radiator fans go on another header and count as fans.

## Air coolers
| # | Model | Published fan speed | Proposed minimum |
|---|---|---|---|
| 1 | Thermalright Peerless Assassin 120 SE | up to 1550 RPM (thermalright.com, read) | 30% |
| 2 | Thermalright Phantom Spirit 120 SE | up to 1500 RPM (thermalright.com, read) | 30% |
| 3 | be quiet! Pure Rock Pro 3 | up to 2000 RPM, about 807 measured at 40% (Cybenetics) | 30% |
| 4 | be quiet! Pure Rock 3 | up to 2000 RPM (bequiet.com, read) | 30% |
| 5 | Cooler Master Hyper 212 Black | 690-2500 RPM | 30% |
| 6 | MSI MAG CoreFrozr AA13 | 510-2070 RPM | 30% |
| 7 | be quiet! Dark Rock 5 | maker's page gone | left out |
| 8 | Cooler Master V4 Alpha 3DHP | 0-2050 front, 0-1850 rear; where it stops is not published | 30%, unconfirmed |
| 9 | Gamdias Boreas M2-51D | 800-2000 RPM (gamdias.com, read) | 30% |
| 10 | Thermalright Phantom Spirit 120 EVO | up to 2150 RPM (thermalright.com, read) | 30% |

Extra: be quiet! Dark Rock 6 and Pro 6 with the switch on Q stop below 40% (bequiet.com, read): 45%. With the switch on P: 30%.

## Case fans
| # | Model | Published | Proposed minimum on the motherboard |
|---|---|---|---|
| 1 | Rosewill RGBF-23001 | 800-1500 RPM, own hub and remote | none, can't be controlled |
| 2 | be quiet! Pure Wings 3 | up to 1600 or 2100 RPM, 125 measured for one version | 30% |
| 3 | Phanteks T30-140 | 0-2500 RPM; Hybrid switch position: stops below 50% | 30%, Hybrid 55% |
| 4 | Corsair RS120 II | 420-2100 RPM, runs from 20%, stops at 0% | 30% |
| 5 | Phanteks T30-120 | 0-3000 RPM; Hybrid: stops below 50% | 30%, Hybrid 55% |
| 6 | Phanteks M25-120 Gen2 | 350-2000 RPM | 30% |
| 7 | Phanteks D30-120 | 250-2000 RPM | 30% |
| 8 | Corsair iCUE LINK RX140 | own hub | none, can't be controlled |
| 9 | Lian Li UNI FAN SL-Infinity 120 | 200-2100 RPM, on the hub VanePilot controls | 20% (hub limit) |
| 10 | Arctic P12 PWM PST | 200-1800 RPM, stops below 5% | 30% |

Skipped: an unbranded 6-pack with a remote, and the Phanteks Nexlinq hub, which isn't a fan.

## In the app
- Left out of "Set up": models on their own hub (Rosewill RGBF-23001, Corsair RX140 and Titan II), and the Lian Li SL-Infinity, which VanePilot controls through its hub.
- Also left out, because no maker's page could be read: be quiet! Silent Loop 2 and Dark Rock 5.
- "No limit found" models use 30% and say so. A fan's minimum can be raised in "Set up", never below its preset.

## Sources
- Lists: https://www.newegg.com/Water-Liquid-Cooling/SubCategory/ID-575?Order=3 , https://www.newegg.com/CPU-Air-Coolers/SubCategory/ID-574?Order=3 , https://www.newegg.com/Case-Fans/SubCategory/ID-573?Order=3
- AIOs: https://storage-asset.msi.com/datasheet/liquid-cooling/mx/MAG-CORELIQUID-A13-360.pdf , https://storage-asset.msi.com/datasheet/liquid-cooling/it/MAG-CORELIQUID-A15-360.pdf , https://storage-asset.msi.com/datasheet/liquid-cooling/au/MAG-CORELIQUID-E360.pdf , https://us.msi.com/Liquid-Cooling/MAG-CORELIQUID-I360/Specification , https://antec.com/product/cooling/luna360-argb , https://www.coolermaster.com/en-global/products/elite-liquid-series/?tab=tech_spec , https://phanteks.com/product/glacier-one-360m25-lcd-black/ , https://phanteks.com/product/glacier-one-360s25-se-black/ , https://www.bequiet.com/en-us/products/silent-loop-3-360mm
- 3-pin pumps run at full speed by default: https://us.msi.com/faq/4168
- Air: https://www.coolermaster.com/en-global/products/hyper-212-black , https://us.msi.com/Air-Cooling/MAG-COREFROZR-AA13/Specification , https://www.cybenetics.com/evaluations/coolers/88/cert/ , https://www.coolermaster.com/en-global/products/v4-alpha-3dhp-black/
- Fans: https://phanteks.com/product/t30-120 , https://phanteks.com/product/t30-140/ , https://phanteks.com/product/d30-120/ , https://www.corsair.com/explorer/diy-builder/fans/corsair-rs-ii-and-rs-ii-argb-fans-everything-you-need-to-know/ , https://lian-li.com/product/uni-fan-sl-infinity/ , https://www.arctic.ac/en/P12-PWM/
