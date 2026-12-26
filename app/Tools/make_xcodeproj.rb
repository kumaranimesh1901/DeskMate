#!/usr/bin/env ruby
# Regenerates DeskMate.xcodeproj from the folders on disk.  gem install xcodeproj && ruby Tools/make_xcodeproj.rb
require 'xcodeproj'
require 'fileutils'

root = File.expand_path('..', __dir__)
Dir.chdir(root)
path = File.join(root, 'DeskMate.xcodeproj')
FileUtils.rm_rf(path)
project = Xcodeproj::Project.new(path)
target = project.new_target(:application, 'DeskMate', :osx, '14.0', nil, :swift)
target.frameworks_build_phase.clear

# Sources, one group per folder
app = project.main_group.new_group('DeskMate', 'DeskMate')
Dir['DeskMate/*/'].sort.each do |dir|
  name = File.basename(dir)
  group = app.new_group(name, name)
  Dir[File.join(dir, '*.swift')].sort.each { |f| target.source_build_phase.add_file_reference(group.new_reference(File.basename(f))) }
end

# Resources are folder references: many characters have a file called idle.webp
resources = project.main_group.new_group('Resources', 'Resources')
%w[Characters Wardrobe Sounds].each do |name|
  ref = resources.new_reference(name)
  ref.last_known_file_type = 'folder'
  target.resources_build_phase.add_file_reference(ref)
end
config = project.main_group.new_group('Config', 'Config')
config.new_reference('Info.plist')
config.new_reference('DeskMate.entitlements')
%w[AppIcon.icns container-migration.plist].each { |f| target.resources_build_phase.add_file_reference(config.new_reference(f)) }
project.main_group.new_reference('README.md')

# The local package with everything that does not need AppKit
package = project.new(Xcodeproj::Project::Object::XCLocalSwiftPackageReference)
package.relative_path = 'DeskMateCore'
project.root_object.package_references << package
product = project.new(Xcodeproj::Project::Object::XCSwiftPackageProductDependency)
product.product_name = 'DeskMateCore'
target.package_product_dependencies << product
build_file = project.new(Xcodeproj::Project::Object::PBXBuildFile)
build_file.product_ref = product
target.frameworks_build_phase.files << build_file

target.build_configurations.each do |c|
  c.build_settings.merge!(
    'ARCHS' => 'arm64',                                    # Apple Silicon only
    'SWIFT_UPCOMING_FEATURE_CONCISE_MAGIC_FILE' => 'YES',  # keeps the builder's folder names out of the app
    'PRODUCT_NAME' => '$(TARGET_NAME)', 'PRODUCT_BUNDLE_IDENTIFIER' => 'com.deskmate.app',
    'INFOPLIST_FILE' => 'Config/Info.plist', 'GENERATE_INFOPLIST_FILE' => 'NO',
    'SWIFT_VERSION' => '5.0', 'MACOSX_DEPLOYMENT_TARGET' => '14.0',
    'CODE_SIGN_STYLE' => 'Automatic', 'CODE_SIGN_IDENTITY' => '-', 'ENABLE_HARDENED_RUNTIME' => 'YES',
    'CODE_SIGN_ENTITLEMENTS' => 'Config/DeskMate.entitlements',   # the sandbox
    'COMBINE_HIDPI_IMAGES' => 'YES', 'LD_RUNPATH_SEARCH_PATHS' => ['$(inherited)', '@executable_path/../Frameworks']
  )
end

# "Make Download" builds the app and packs it into Download/DeskMate.dmg
download = project.new_aggregate_target('Make Download', [target], :osx, '14.0')
download.build_configurations.each { |c| c.build_settings.merge!('ENABLE_USER_SCRIPT_SANDBOXING' => 'NO', 'PRODUCT_NAME' => 'Make Download') }
phase = download.new_shell_script_build_phase('Make DeskMate.dmg')
phase.shell_path = '/bin/bash'
phase.shell_script = %q(exec /bin/bash "$SRCROOT/Scripts/package.sh" "$BUILT_PRODUCTS_DIR/DeskMate.app") + "\n"
phase.always_out_of_date = '1'
project.root_object.attributes['LastUpgradeCheck'] = '1600'
project.save

# A shared scheme that runs the app and the package's tests
scheme = Xcodeproj::XCScheme.new
scheme.configure_with_targets(target, nil, launch_target: true)
# Without a runnable, Run only builds. Each action needs its own.
[scheme.launch_action, scheme.profile_action].each do |action|
  action.buildable_product_runnable = Xcodeproj::XCScheme::BuildableProductRunnable.new(target, 0)
end
scheme.save_as(path, 'DeskMate', true)
file = File.join(path, 'xcshareddata/xcschemes/DeskMate.xcscheme')
xml = File.read(file)
tests = <<~XML
  <Testables>
           <TestableReference skipped = "NO">
              <BuildableReference
                 BuildableIdentifier = "primary"
                 BlueprintIdentifier = "DeskMateCoreTests"
                 BuildableName = "DeskMateCoreTests"
                 BlueprintName = "DeskMateCoreTests"
                 ReferencedContainer = "container:DeskMateCore">
              </BuildableReference>
           </TestableReference>
        </Testables>
XML
replaced = xml.sub(%r{<Testables>.*?</Testables>}m, tests.strip)
abort 'The scheme has no Testables section' if replaced == xml
File.write(file, replaced)

# ⌘B uses the configuration of the Run action, so this scheme runs in Release.
scheme = Xcodeproj::XCScheme.new
scheme.add_build_target(download)
scheme.launch_action.build_configuration = 'Release'
scheme.save_as(path, 'Make Download', true)
puts "Wrote #{path}"
