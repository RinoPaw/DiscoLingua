from audit_sheet_terms import load
cn=load('Chinese');en=load('English')
import re
def allow(k):
 if k.startswith('Abilities/'):return False
 if k.startswith('Thoughts/'):
  if k.split('/')[-1] not in ('Description','CompletionDescription'):return False
 elif not k.startswith('Actors/'):return True
 return sum(c.isalnum() for c in re.sub(r'<[^>]+>','',cn[k]))>4
for cat in ['Skills','Abilities','Actors','Thoughts']:
 keys=[k for k in cn if k.startswith(cat+'/') and k in en]
 print(cat,'dual',sum(allow(k) for k in keys),'single',sum(not allow(k) for k in keys))
assert allow('Skills/SKILL_NAME_INLAND_EMPIRE')
assert not allow('Abilities/ABILITY_NAME_PSY')
assert allow('Actors/0x010000040000076F/short_description')
assert not allow('Thoughts/aces_high/DisplayName')
assert allow('Thoughts/aces_high/Description')
assert allow('Thoughts/aces_high/CompletionDescription')
print('Six field checks passed')
