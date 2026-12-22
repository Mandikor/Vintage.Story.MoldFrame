# Mold Frame TODO

## Verified

- [x] Test crafting all four sizes in Survival, including combining and splitting frames.
- [x] Verify size names, Creative tab, empty-frame stack limit and first- and third-person held models.
- [x] Verify mold selection, insertion, removal and compaction across the four frame sizes.
- [x] Test compatible Primitive Survival molds, oversized mold rejection and legacy fired-mold variants.
- [x] Verify heat damage on every side, above the frame and along the upper cells of tall frames.
- [x] Test Carry On pickup, carrying speeds, heat restrictions, preservation of contents and placement orientation.
- [x] Test xSkills Fork casting XP and Smelter savings, including the final pour with metal left in the crucible.
- [x] Test Ardyn Leveling Foundry XP in Survival, metal savings, faster pouring and cooling protection.
- [x] Test Wear and Tear wear, breakage and durability preservation through removal, reinsertion and transport.
- [x] Add the mod icon and pass 241 local automated checks.
- [x] Package version 0.2.0 and verify the archive structure, metadata, icon and assets against the project.
- [x] Confirm that the game starts with the packaged 0.2.0 mod installed.
- [x] Verify the contents of the 0.2.1 release ZIP.
- [x] Test xSkills Fork, Null Skills, Prosequor and Journeyman Skills separately and confirm their expected casting XP behavior.
- [x] Confirm that Ardyn Leveling 1.0.87 awards Foundry XP when collecting a tool head from a framed mold in Survival.
- [x] In Vintage Story 1.22.8, pour into mixed ingot and tool molds, save and reload a partially filled ingot mold, finish the pour and collect the ingot.
- [x] Verify ingot mold rendering, individual targeting and pouring into four cavities, removal of empty molds and compaction.
- [x] Refill a vacant ingot slot beneath a tool mold in-game.
- [x] Verify that the compact ingot tooltip shows the relevant casting information in-game.
- [x] Confirm the bulk-pour animation and bottom-to-top order in-game. Check that single-cavity pouring still works as before.
- [x] Verify framed ingot XP in-game with xSkills Fork, Null Skills, Prosequor and Ardyn Leveling.
- [x] Verify Wear and Tear 1.6.1 ingot mold wear on collection, percentage durability in the cavity tooltip and individual breakage at zero durability.
- [x] Confirm in-game that Carry On displays its empty-hands icon and Shift pickup hint on the frame.
- [x] Confirm in-game that the bulk-pour section renders in the handbook and the interaction hint appears when targeting the frame base.

## Outstanding validation

### Dedicated-server tests for Mold Frame 0.2.2

**Paused.** Resume when a second player is available.

Use Vintage Story 1.22.8, two players and a disposable world. Place an L or XL frame with ingot and tool molds inside a claim. At least one mold should sit above the base block. Record the units in the crucibles and the target cavities before each pour.

#### Claim permissions

- [ ] **Without claim use permission.** Have Player B Shift-right-click with a crucible to try pouring into a lower mold and then an upper mold. The fill levels and crucible contents should stay the same. Verify that Player B also cannot collect a cast or remove an empty mold.
- [ ] **With claim use permission.** Grant Player B access and repeat the same actions. Player B should be able to fill the targeted mold, collect the cast and remove an empty mold. Both players should see the same fill levels.
- [ ] **Revoke permission mid-pour.** The pour should stop. Metal already transferred should remain in the cavity, with the rest in the crucible.

#### Simultaneous pouring and collection

- [ ] **Separate cavities.** Have both players pour into different cavities on the same layer at the same time, preferably using different metals. Each cavity should receive only the metal poured into it.
- [ ] **Same cavity.** Have both players pour the same metal into one nearly full cavity at the same time. The fill must stay within capacity, and the total units lost from both crucibles must equal the units added to the cavity.
- [ ] **Same cast.** Have both players try to collect the same hardened ingot at the same time. The mold should yield exactly one ingot in total. Both players should see an empty cavity after reconnecting.

#### Bulk pouring

For these tests, disable casting bonuses and use an L or XL frame with empty, partially filled and full cavities on multiple levels. To start bulk pouring, target the frame overview at the base and hold right-click with a crucible of liquid metal.

- [ ] **Claim permissions.** Have Player B try a bulk pour without use permission, then repeat after granting permission. With access denied, every cavity and the crucible should stay unchanged. With access granted, both players should see eligible cavities fill from the bottom up. Revoke permission after the first transfer while Player B is still holding right-click. Verify that further transfer stops and the metal already poured stays in the frame.
- [ ] **Two bulk pours into the same frame.** Have both players start at the same time with the same metal and a nearly full bottom cavity. Repeat with different metals in the two crucibles. Check that no cavity exceeds capacity, partially filled cavities receive only matching metal, and both clients see the same final state. Repeat with one player bulk pouring and the other targeting a cavity that the bulk pour will reach.
- [ ] **Metal balance.** Record the units in both crucibles and in every cavity before and after each run. For each metal, the total decrease across the crucibles must equal the total increase across the cavities. Include a run with only one unit left in a crucible and a run where the frame fills with metal still in the crucibles. Release right-click partway through and verify that the counts stay stable until a new pour starts. Reconnect both players and check the recorded final counts.

### Other checks

- [ ] Repeat save and reload checks with partially filled molds, warm casts and worn molds in a mixed stack.
- [ ] Verify mixed-mod combinations, including Paxel mold reuse settings and simultaneous leveling integrations.
- [ ] Review the localized handbook guides for wording and consistency with the current controls.
