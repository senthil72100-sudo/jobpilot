import os

directory = 'frontend/flutter_app/lib'
replacements = {
    'JP.bgLight': 'JP.bgDark',
    'JP.surfaceLight': 'JP.surfaceDark',
    'JP.borderLight': 'JP.borderDark',
    'JP.textPrimary': 'JP.textOnDark',
    'JP.textSecondary': 'JP.textOnDarkMuted',
    'JP.textMuted': 'JP.textOnDarkMuted',
    'JP.cardLight': 'JP.cardDark'
}

for root, _, files in os.walk(directory):
    for file in files:
        if file.endswith('.dart'):
            filepath = os.path.join(root, file)
            with open(filepath, 'r') as f:
                content = f.read()
            
            original = content
            for old, new in replacements.items():
                content = content.replace(old, new)
                
            if original != content:
                with open(filepath, 'w') as f:
                    f.write(content)
                print(f'Updated {filepath}')
