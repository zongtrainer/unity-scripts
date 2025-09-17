#!/usr/bin/env python3
import os
import re

def fix_file(filepath):
    with open(filepath, 'r', encoding='utf-8') as f:
        content = f.read()
    
    # Replace FindObjectOfType with FindFirstObjectByType
    original_content = content
    content = re.sub(r'FindObjectOfType<([^>]+)>\(\)', r'FindFirstObjectByType<\1>()', content)
    content = re.sub(r'FindObjectOfType\(', r'FindFirstObjectByType(', content)
    
    if content != original_content:
        with open(filepath, 'w', encoding='utf-8') as f:
            f.write(content)
        return True
    return False

# Get all C# files
script_dir = "/home/jyp-mgt/Smart_Teaching/Assets/Scripts"
count = 0

for root, dirs, files in os.walk(script_dir):
    for file in files:
        if file.endswith('.cs'):
            filepath = os.path.join(root, file)
            if fix_file(filepath):
                count += 1
                print(f"Fixed: {filepath}")

print(f"\nTotal files fixed: {count}")